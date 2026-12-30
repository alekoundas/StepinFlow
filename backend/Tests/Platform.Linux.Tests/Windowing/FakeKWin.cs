using Core.Models.Business;
using Platform.Linux.Shell;
using System.Text.Json;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.Windowing
{
    /// <summary>
    /// Stands where KWin stands, on a test's bus: takes scripts as KWin does, and has Node execute
    /// each on the test's windows, in fake-kwin.mjs.
    /// </summary>
    public sealed class FakeKWin : IPathMethodHandler, IDisposable
    {
        private readonly DBusConnection _connection;
        private readonly string _busAddress;
        private readonly string _desktopFile = System.IO.Path.GetTempFileName();
        private readonly ITestOutputHelper? _output = TestContext.Current.TestOutputHelper;

        private readonly Lock _lock = new Lock();
        private readonly List<Script> _scripts = new List<Script>();
        private readonly List<string> _files = new List<string>();
        private readonly List<string> _texts = new List<string>();

        private FakeKWin(string busAddress)
        {
            _busAddress = busAddress;
            _connection = new DBusConnection(busAddress);
        }

        /// <summary>It has a script of every name already.</summary>
        public bool TakesNoScript { get; set; }

        /// <summary>It takes a script and never executes it.</summary>
        public bool IsStuck { get; set; }

        public string Path
        {
            get { return "/Scripting"; }
        }

        public bool HandlesChildPaths
        {
            get { return false; }
        }

        /// <summary>Skips the test where Node cannot execute the script.</summary>
        public static async Task<FakeKWin> StartAsync(string busAddress, FakeDesktop desktop)
        {
            Assert.SkipUnless(IsInstalled("node") && IsInstalled("dbus-send"), "Only where Node and dbus-send are installed.");

            FakeKWin kwin = new FakeKWin(busAddress);
            await File.WriteAllTextAsync(kwin._desktopFile, JsonSerializer.Serialize(desktop, JsonSerializerOptions.Web));

            await kwin._connection.ConnectAsync();
            kwin._connection.AddMethodHandler(kwin);
            await kwin._connection.RequestNameAsync("org.kde.KWin", RequestNameOptions.None);

            // Off the thread that reads the connection, which a test asking StepinFlow would block.
            await Task.Yield();
            return kwin;
        }

        /// <summary>The names of the scripts it has.</summary>
        public List<string> Scripts()
        {
            lock (_lock)
                return _scripts.Select(x => x.Name).ToList();
        }

        /// <summary>The file of every script it was ever given.</summary>
        public List<string> Files()
        {
            lock (_lock)
                return _files.ToList();
        }

        /// <summary>What each of them held.</summary>
        public List<string> Texts()
        {
            lock (_lock)
                return _texts.ToList();
        }

        /// <summary>As after a crash, when the desktop starts it again at once, without its scripts.</summary>
        public async Task StartAgainAsync()
        {
            List<Script> scripts;
            lock (_lock)
                scripts = _scripts.ToList();

            foreach (Script script in scripts)
            {
                Unload(script.Name);
                await script.Execution;
            }
        }

        /// <summary>Takes a script and executes it, for a test that stands in for StepinFlow too.</summary>
        public void Execute(string file, string name)
        {
            Load(file, name);
            Start();
        }

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            Reader arguments = context.Request.GetBodyReader();

            switch (context.Request.MemberAsString)
            {
                case "loadScript":
                    string file = arguments.ReadString();
                    int id = Load(file, arguments.ReadString());
                    using (MessageWriter writer = context.CreateReplyWriter("i"))
                    {
                        writer.WriteInt32(id);
                        context.Reply(writer.CreateMessage());
                    }

                    break;

                // It answers before the script is read.
                case "start":
                    using (MessageWriter writer = context.CreateReplyWriter(null))
                        context.Reply(writer.CreateMessage());

                    Start();
                    break;

                case "unloadScript":
                    bool isUnloaded = Unload(arguments.ReadString());
                    using (MessageWriter writer = context.CreateReplyWriter("b"))
                    {
                        writer.WriteBool(isUnloaded);
                        context.Reply(writer.CreateMessage());
                    }

                    break;

                default:
                    context.ReplyUnknownMethodError();
                    break;
            }

            return ValueTask.CompletedTask;
        }

        public void Dispose()
        {
            foreach (string name in Scripts())
                Unload(name);

            _connection.Dispose();
            File.Delete(_desktopFile);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Its id, or -1 when there is one of that name already.
        private int Load(string file, string name)
        {
            lock (_lock)
            {
                _files.Add(file);
                _texts.Add(File.ReadAllText(file));
                if (TakesNoScript || _scripts.Any(x => x.Name == name))
                    return -1;

                _scripts.Add(new Script(name, file));
                return _scripts.Count - 1;
            }
        }

        // Every script it has not started yet, as KWin does.
        private void Start()
        {
            lock (_lock)
            {
                foreach (Script script in _scripts.Where(x => !x.IsStarted && !IsStuck))
                {
                    script.IsStarted = true;
                    script.Execution = ExecuteAsync(script);
                }
            }
        }

        private bool Unload(string name)
        {
            lock (_lock)
            {
                Script? script = _scripts.FirstOrDefault(x => x.Name == name);
                if (script == null)
                    return false;

                _scripts.Remove(script);
                script.Stop.Cancel();
                return true;
            }
        }

        private async Task ExecuteAsync(Script script)
        {
            string harness = System.IO.Path.Combine(AppContext.BaseDirectory, "Windowing", "fake-kwin.mjs");

            try
            {
                ShellOutput node = await new ShellService().ExecuteAsync($"node '{harness}' '{script.File}' '{_busAddress}' '{_desktopFile}'", string.Empty, script.Stop.Token);
                _output?.WriteLine("The script ended by itself: " + node.StandardError);
            }
            catch (OperationCanceledException)
            {
                // Taken out.
            }
        }

        private static bool IsInstalled(string program)
        {
            return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                .Split(System.IO.Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Any(x => File.Exists(System.IO.Path.Combine(x, program)));
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class Script
        {
            public Script(string name, string file)
            {
                Name = name;
                File = file;
            }

            public string Name { get; }
            public string File { get; }
            public bool IsStarted { get; set; }
            public Task Execution { get; set; } = Task.CompletedTask;
            public CancellationTokenSource Stop { get; } = new CancellationTokenSource();
        }
    }
}
