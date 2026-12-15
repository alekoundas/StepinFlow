using Core.Helpers;
using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Windowing
{
    /// <summary>
    /// StepinFlow's script inside KWin, kwin-windows.js, which finds, places and closes KDE's windows.
    /// The first request has KWin load it, and it stays until StepinFlow closes.
    ///
    /// Nothing can call a script in KWin, so the script calls StepinFlow. That call is held until
    /// there is a request, which is its answer, and the script's next call says what came of it.
    /// </summary>
    public sealed class KWinScript : IDisposable
    {
        private const string RESOURCE = "kwin-windows.js";

        // KWin takes a few milliseconds for either. One that has not answered by then is stuck.
        private const int LOADS_WITHIN_MS = 5_000;
        private const int ANSWERS_WITHIN_MS = 5_000;

        private const string NO_WINDOWS = "Windows cannot be found or changed: ";
        private const string NO_ANSWER = "KDE's window manager does not answer.";

        // KWin gives up on a call after 25 seconds.
        private static readonly TimeSpan LONGEST_HOLD = TimeSpan.FromSeconds(20);

        private static readonly JsonSerializerOptions JSON = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        private readonly TimeProvider _timeProvider;
        private readonly string? _sessionBus;
        private readonly string _unsupportedReason;

        // One request at a time, held until it is answered.
        private readonly Lock _lock = new Lock();
        private LoadedScript? _loaded;
        private bool _isDisposed;

        public KWinScript(TimeProvider timeProvider) : this(timeProvider, DBusAddress.Session, LinuxDesktop.UnsupportedReason())
        {
        }

        /// <summary>For a test, which brings a bus of its own, and KWin on it.</summary>
        public KWinScript(TimeProvider timeProvider, string? sessionBus, string unsupportedReason)
        {
            _timeProvider = timeProvider;
            _sessionBus = sessionBus;
            _unsupportedReason = unsupportedReason;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>
        /// Has the script do one thing, and waits for the windows it was about, as they are after it.
        /// Throws when KWin does not answer; the request after that has the script loaded anew.
        /// </summary>
        public List<KWinWindow> Ask(KWinRequest request)
        {
            lock (_lock)
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);
                if (_unsupportedReason.Length > 0)
                    throw new InvalidOperationException(_unsupportedReason);

                _loaded ??= Load();
                if (!_loaded.Calls.TryTake(out MethodContext? call, LOADS_WITHIN_MS))
                    throw Lost(_loaded);

                using (call)
                    DBusKWin.Answer(call, JsonSerializer.Serialize(request, JSON));

                if (!_loaded.Answers.TryTake(out string? text, ANSWERS_WITHIN_MS))
                    throw Lost(_loaded);

                KWinAnswer answer = JsonSerializer.Deserialize<KWinAnswer>(text, JSON) ?? new KWinAnswer();
                if (answer.Error.Length > 0)
                    throw new InvalidOperationException(NO_WINDOWS + answer.Error);

                return answer.Windows;
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        private LoadedScript Load()
        {
            if (string.IsNullOrEmpty(_sessionBus))
                throw new InvalidOperationException(NO_WINDOWS + "this session has no D-Bus session bus, which KDE's window manager is asked over.");

            LoadedScript script = new LoadedScript(new DBusConnection(_sessionBus));
            script.Renewal = _timeProvider.CreateTimer((object? state) => Renew(script), null, LONGEST_HOLD, LONGEST_HOLD);

            _ = Task.Run(() => LoadAsync(script));
            return script;
        }

        // Done once the script has called, or failed with why, which ends the wait for its call.
        private async Task LoadAsync(LoadedScript script)
        {
            string file = string.Empty;

            try
            {
                long began = _timeProvider.GetTimestamp();
                await script.Connection.ConnectAsync();
                script.Connection.AddMethodHandler(script);

                file = Path.Combine(PathHelper.GetTempDataPath(), script.Name + ".js");
                await File.WriteAllTextAsync(file, $"const SERVICE = \"{script.Connection.UniqueName}\";\nconst SCRIPT = \"{script.Name}\";\n{await ReadScriptAsync()}");

                if (!await DBusKWin.LoadScriptAsync(script.Connection, file, script.Name))
                    throw new InvalidOperationException("KDE's window manager did not take StepinFlow's script.");

                await DBusKWin.StartScriptsAsync(script.Connection);
                await script.FirstCall.Task.WaitAsync(TimeSpan.FromMilliseconds(LOADS_WITHIN_MS), _timeProvider);
                Console.Error.WriteLine($"[KWin] The window script was loaded in {_timeProvider.GetElapsedTime(began).TotalMilliseconds:0} ms.");
            }
            catch (Exception ex)
            {
                script.WhyNot = ex.Message;
                if (ex is TimeoutException)
                    script.WhyNot = NO_ANSWER;

                script.Calls.CompleteAdding();
            }
            finally
            {
                // KWin reads it after it has answered, so not before the script's first call.
                if (file.Length > 0)
                    File.Delete(file);
            }
        }

        // Nothing to do yet: the script calls again at once.
        private static void Renew(LoadedScript script)
        {
            if (!script.Calls.TryTake(out MethodContext? call))
                return;

            using (call)
                DBusKWin.Answer(call, string.Empty);
        }

        private InvalidOperationException Lost(LoadedScript script)
        {
            string whyNot = script.WhyNot;
            if (whyNot.Length == 0)
                whyNot = NO_ANSWER;

            Console.Error.WriteLine("[KWin] The window script was lost: " + whyNot);
            Unload(script);
            _loaded = null;

            return new InvalidOperationException(NO_WINDOWS + whyNot);
        }

        private static void Unload(LoadedScript script)
        {
            script.Renewal?.Dispose();
            DBusKWin.UnloadScript(script.Connection, script.Name);
            script.Connection.Dispose();
        }

        private static async Task<string> ReadScriptAsync()
        {
            using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(RESOURCE)!;
            using StreamReader reader = new StreamReader(stream);
            return await reader.ReadToEndAsync();
        }


        // ================================================================
        // Dispose
        // ================================================================

        public void Dispose()
        {
            lock (_lock)
            {
                if (_isDisposed)
                    return;

                _isDisposed = true;
                if (_loaded != null)
                    Unload(_loaded);
            }
        }


        // ================================================================
        // Private types
        // ================================================================

        // The script as KWin has it, and the connection it calls, which is its own: what one that was
        // lost still says reaches nobody.
        private sealed class LoadedScript : IPathMethodHandler
        {
            public LoadedScript(DBusConnection connection)
            {
                Connection = connection;
            }

            public DBusConnection Connection { get; }

            // KWin refuses a second script of a name.
            public string Name { get; } = "stepinflow-windows-" + Guid.NewGuid().ToString("N");
            public string WhyNot { get; set; } = string.Empty;
            public ITimer? Renewal { get; set; }

            // The script's call, while it waits for something to do, and what came of its last request.
            public BlockingCollection<MethodContext> Calls { get; } = new BlockingCollection<MethodContext>();
            public BlockingCollection<string> Answers { get; } = new BlockingCollection<string>();
            public TaskCompletionSource FirstCall { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            public string Path
            {
                get { return DBusKWin.CALLBACK_PATH; }
            }

            public bool HandlesChildPaths
            {
                get { return false; }
            }

            public ValueTask HandleMethodAsync(MethodContext context)
            {
                if (context.Request.MemberAsString != DBusKWin.CALLBACK_METHOD)
                {
                    context.ReplyUnknownMethodError();
                    return ValueTask.CompletedTask;
                }

                string answer = DBusKWin.ReadCall(context);
                if (answer.Length > 0)
                    Answers.Add(answer);

                // Answered later, by the next request.
                context.DisposesAsynchronously = true;
                Calls.Add(context);
                FirstCall.TrySetResult();

                return ValueTask.CompletedTask;
            }
        }
    }
}
