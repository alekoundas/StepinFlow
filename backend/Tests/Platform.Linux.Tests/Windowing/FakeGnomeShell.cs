using Core.Models.Business;
using Platform.Linux.Shell;
using System.Net.Sockets;
using System.Text.Json;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.Windowing
{
    /// <summary>
    /// Stands where GNOME Shell stands, on a test's bus. It looks for extensions once, as it starts: a
    /// sign-out is to dispose it and start another. Turning one on, turning it off and removing it go as
    /// GNOME Shell's do (46 to 51). Where the test brings windows, Node executes the extension on them, in
    /// fake-gnome.mjs.
    /// </summary>
    public sealed class FakeGnomeShell : IPathMethodHandler, IDisposable
    {
        private const string SHELL_PATH = "/org/gnome/Shell";
        private const string UNKNOWN_METHOD = "org.freedesktop.DBus.Error.UnknownMethod";

        // Where an extension stands, by GNOME Shell's numbers.
        private const int ACTIVE = 1;
        private const int INACTIVE = 2;
        private const int FAILED = 3;
        private const int OUT_OF_DATE = 4;
        private const int INITIALIZED = 6;
        private const int UNINSTALLED = 99;

        // GNOME 51 answers that an extension is on before it is.
        private static readonly TimeSpan TURNED_ON_AFTER = TimeSpan.FromMilliseconds(100);

        private readonly DBusConnection _connection;
        private readonly FakeGnomeAccount _account;
        private readonly string _version;
        private readonly FakeDesktop? _desktop;
        private readonly Dictionary<string, Extension> _extensions = new Dictionary<string, Extension>();
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();

        // One thing at a time, as GNOME Shell has a single thread.
        private readonly SemaphoreSlim _turn = new SemaphoreSlim(1, 1);

        // Node, which executes one extension.
        private StreamReader? _fromNode;
        private StreamWriter? _toNode;

        private FakeGnomeShell(string busAddress, FakeGnomeAccount account, FakeDesktop? desktop)
        {
            _connection = new DBusConnection(busAddress);
            _account = account;
            _version = account.GnomeVersion;
            _desktop = desktop;
        }

        /// <summary>What an extension throws as GNOME Shell loads it. Empty when it loads.</summary>
        public string LoadError { get; set; } = string.Empty;

        /// <summary>What its loading of an extension waits for. By then it has said that it is turned on.</summary>
        public Task LoadsAfter { get; set; } = Task.CompletedTask;

        /// <summary>What its answers wait for. On something that never ends it is stuck.</summary>
        public Task AnswersAfter { get; set; } = Task.CompletedTask;

        public string Path
        {
            get { return "/"; }
        }

        // Its own object, and whatever an extension puts beside it.
        public bool HandlesChildPaths
        {
            get { return true; }
        }

        /// <summary>A sign-in. The desktop is the windows an extension finds, for a test that asks for any.</summary>
        public static async Task<FakeGnomeShell> StartAsync(string busAddress, FakeGnomeAccount account, FakeDesktop? desktop = null)
        {
            Assert.SkipUnless(desktop == null || IsInstalled("node"), "Only where Node is installed.");

            FakeGnomeShell shell = new FakeGnomeShell(busAddress, account, desktop);
            await shell._connection.ConnectAsync();
            await shell.LookForExtensionsAsync();
            shell._connection.AddMethodHandler(shell);

            // In the bus's queue for the name, as it notices a moment later that the one before has signed out.
            TaskCompletionSource hasName = new TaskCompletionSource();
            await shell._connection.QueueNameRequestAsync("org.gnome.Shell", RequestNameOptions.None, (string name, object? state) => hasName.TrySetResult(), null, null, emitOnCapturedContext: false);
            await hasName.Task.WaitAsync(TimeSpan.FromSeconds(10));

            // Off the thread that reads the connection, which a test asking StepinFlow would block.
            await Task.Yield();
            return shell;
        }

        /// <summary>The switch of one extension in GNOME's Extensions app.</summary>
        public async Task TurnAsync(string uuid, bool isOn)
        {
            if (isOn)
                _account.TurnedOn.Add(uuid);
            else
                _account.TurnedOn.Remove(uuid);

            await FollowSwitchesAsync();
        }

        /// <summary>The switch above them all.</summary>
        public async Task TurnAllAsync(bool isOn)
        {
            _account.AreExtensionsOn = isOn;
            await FollowSwitchesAsync();
        }

        /// <summary>A locked screen has no extensions, and an unlocked one has them again.</summary>
        public async Task LockAsync(bool isLocked)
        {
            foreach (Extension extension in _extensions.Values.ToList())
            {
                if (isLocked)
                    await UnloadAsync(extension, INACTIVE);
                else if (extension.IsEnabled)
                    await LoadAsync(extension);
            }
        }

        public async ValueTask HandleMethodAsync(MethodContext context)
        {
            await AnswersAfter.WaitAsync(_closing.Token);

            if (context.Request.PathAsString != SHELL_PATH)
            {
                await AskExtensionAsync(context);
                return;
            }

            Reader arguments = context.Request.GetBodyReader();
            string first = arguments.ReadString();

            switch ($"{context.Request.InterfaceAsString}.{context.Request.MemberAsString}")
            {
                case "org.gnome.Shell.Extensions.GetExtensionInfo":
                    ReplyExtension(context, _extensions.GetValueOrDefault(first));
                    break;

                case "org.gnome.Shell.Extensions.EnableExtension":
                    ReplyWhether(context, _extensions.ContainsKey(first));
                    if (_extensions.ContainsKey(first))
                        _ = TurnOnLaterAsync(first);
                    break;

                // Its folder goes before the answer, and the extension itself just after.
                case "org.gnome.Shell.Extensions.UninstallExtension":
                    if (_extensions.TryGetValue(first, out Extension? removed))
                        Directory.Delete(removed.Folder, recursive: true);

                    ReplyWhether(context, removed != null);
                    if (removed != null)
                    {
                        await UnloadAsync(removed, UNINSTALLED);
                        _extensions.Remove(first);
                    }

                    break;

                case "org.freedesktop.DBus.Properties.Get" when first == "org.gnome.Shell.Extensions":
                    ReplyProperty(context, arguments.ReadString());
                    break;

                default:
                    context.ReplyUnknownMethodError();
                    break;
            }
        }

        public void Dispose()
        {
            _closing.Cancel();
            _connection.Dispose();
            _fromNode?.Dispose();
        }


        // ================================================================
        // Private methods - the extensions
        // ================================================================

        private async Task LookForExtensionsAsync()
        {
            foreach (string folder in Directory.GetDirectories(_account.ExtensionsFolder))
            {
                using JsonDocument metadata = JsonDocument.Parse(await File.ReadAllTextAsync(System.IO.Path.Combine(folder, "metadata.json")));
                string uuid = metadata.RootElement.GetProperty("uuid").GetString() ?? string.Empty;
                if (uuid != System.IO.Path.GetFileName(folder))
                    throw new InvalidOperationException($"GNOME Shell takes no extension whose uuid, {uuid}, is not its folder's name.");

                Extension extension = new Extension(uuid, folder);
                if (!metadata.RootElement.GetProperty("shell-version").EnumerateArray().Any(x => x.GetString() == _version.Split('.')[0]))
                    extension.State = OUT_OF_DATE;

                _extensions.Add(uuid, extension);
            }

            await FollowSwitchesAsync();
        }

        private async Task TurnOnLaterAsync(string uuid)
        {
            await Task.Delay(TURNED_ON_AFTER);
            await TurnAsync(uuid, isOn: true);
        }

        private async Task FollowSwitchesAsync()
        {
            foreach (Extension extension in _extensions.Values.ToList())
            {
                bool wasEnabled = extension.IsEnabled;
                extension.IsEnabled = _account.AreExtensionsOn && _account.TurnedOn.Contains(extension.Uuid);
                if (extension.IsEnabled == wasEnabled)
                    continue;

                SayChanged(extension);
                if (extension.IsEnabled)
                    await LoadAsync(extension);
                else
                    await UnloadAsync(extension, INACTIVE);
            }
        }

        private async Task LoadAsync(Extension extension)
        {
            if (extension.State != INITIALIZED && extension.State != INACTIVE)
                return;

            await LoadsAfter;

            string error = LoadError;
            if (error.Length == 0 && _desktop != null && extension.State == INITIALIZED)
                error = await LoadInNodeAsync(extension.Folder, _desktop);
            if (error.Length == 0 && _toNode != null)
                error = (await TellNodeAsync(new { type = "enable" })).Error;

            extension.State = ACTIVE;
            extension.Error = error;
            if (error.Length > 0)
                extension.State = FAILED;

            SayChanged(extension);
        }

        private async Task UnloadAsync(Extension extension, int state)
        {
            if (extension.State == ACTIVE && _toNode != null)
                await TellNodeAsync(new { type = "disable" });

            if (extension.State == ACTIVE || state == UNINSTALLED)
            {
                extension.State = state;
                SayChanged(extension);
            }
        }


        // ================================================================
        // Private methods - Node
        // ================================================================

        // Empty, or what the extension threw.
        private async Task<string> LoadInNodeAsync(string folder, FakeDesktop desktop)
        {
            string socketPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"sflw-{Guid.NewGuid():N}.sock");
            using Socket listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            listener.Bind(new UnixDomainSocketEndPoint(socketPath));
            listener.Listen();

            Task<Socket> connecting = listener.AcceptAsync(_closing.Token).AsTask();
            if (await Task.WhenAny(connecting, ExecuteNodeAsync(socketPath)) != connecting)
                throw new InvalidOperationException("Node ended before it connected.");

            File.Delete(socketPath);
            NetworkStream stream = new NetworkStream(await connecting, ownsSocket: true);
            _fromNode = new StreamReader(stream);
            _toNode = new StreamWriter(stream) { AutoFlush = true };

            return (await TellNodeAsync(new { type = "load", folder, desktop, version = _version })).Error;
        }

        private async Task ExecuteNodeAsync(string socketPath)
        {
            string harness = System.IO.Path.Combine(AppContext.BaseDirectory, "Windowing", "fake-gnome.mjs");
            ITestOutputHelper? output = TestContext.Current.TestOutputHelper;

            try
            {
                ShellOutput node = await new ShellService().ExecuteAsync($"node --no-warnings --experimental-vm-modules '{harness}' '{socketPath}'", string.Empty, _closing.Token);
                output?.WriteLine("Node ended by itself: " + node.StandardError);
            }
            catch (OperationCanceledException)
            {
                // Signed out.
            }
        }

        private async Task<NodeAnswer> TellNodeAsync(object request)
        {
            await _turn.WaitAsync();
            try
            {
                await _toNode!.WriteLineAsync(JsonSerializer.Serialize(request, JsonSerializerOptions.Web));
                string? answer = await _fromNode!.ReadLineAsync();
                return JsonSerializer.Deserialize<NodeAnswer>(answer!, JsonSerializerOptions.Web)!;
            }
            finally
            {
                _turn.Release();
            }
        }

        private async Task AskExtensionAsync(MethodContext context)
        {
            NodeAnswer answer = new NodeAnswer();
            if (_toNode != null)
            {
                answer = await TellNodeAsync(new
                {
                    type = "call",
                    path = context.Request.PathAsString,
                    @interface = context.Request.InterfaceAsString,
                    method = context.Request.MemberAsString,
                    arguments = ReadArguments(context.Request),
                });
            }

            if (answer.Error.Length > 0)
            {
                context.ReplyError(answer.ErrorName ?? "org.gnome.gjs.JSError.Error", answer.Error);
            }
            else if (answer.Signature == null)
            {
                context.ReplyError(UNKNOWN_METHOD, $"Object does not exist at path “{context.Request.PathAsString}”");
            }
            else
            {
                using MessageWriter writer = context.CreateReplyWriter(answer.Signature.Length > 0 ? answer.Signature : null);
                if (answer.Signature == "s")
                    writer.WriteString(answer.Value.GetString()!);
                else if (answer.Signature == "u")
                    writer.WriteUInt32(answer.Value.GetUInt32());

                context.Reply(writer.CreateMessage());
            }
        }

        // As GJS hands them to the extension: a string or a number each.
        private static List<object> ReadArguments(Message request)
        {
            List<object> arguments = new List<object>();
            Reader reader = request.GetBodyReader();
            foreach (char type in request.SignatureAsString)
            {
                if (type == 's')
                    arguments.Add(reader.ReadString());
                else if (type == 'u')
                    arguments.Add(reader.ReadUInt32());
                else
                    throw new InvalidOperationException($"The fake hands the extension no argument of type {type}.");
            }

            return arguments;
        }


        // ================================================================
        // Private methods - D-Bus
        // ================================================================

        private void SayChanged(Extension extension)
        {
            using MessageWriter writer = _connection.GetMessageWriter();
            writer.WriteSignalHeader(null, SHELL_PATH, "org.gnome.Shell.Extensions", "ExtensionStateChanged", "sa{sv}");
            writer.WriteString(extension.Uuid);
            writer.WriteDictionary(Serialize(extension));
            _connection.TrySendMessage(writer.CreateMessage());
        }

        private static void ReplyExtension(MethodContext context, Extension? extension)
        {
            Dictionary<string, VariantValue> answer = new Dictionary<string, VariantValue>();
            if (extension != null)
                answer = Serialize(extension);

            using MessageWriter writer = context.CreateReplyWriter("a{sv}");
            writer.WriteDictionary(answer);
            context.Reply(writer.CreateMessage());
        }

        // Every number a double, and the metadata's own keys among the others.
        private static Dictionary<string, VariantValue> Serialize(Extension extension)
        {
            return new Dictionary<string, VariantValue>
            {
                { "uuid", VariantValue.String(extension.Uuid) },
                { "name", VariantValue.String("StepinFlow") },
                { "type", VariantValue.Double(2) },
                { "state", VariantValue.Double(extension.State) },
                { "enabled", VariantValue.Bool(extension.IsEnabled) },
                { "path", VariantValue.String(extension.Folder) },
                { "error", VariantValue.String(extension.Error) },
            };
        }

        private static void ReplyWhether(MethodContext context, bool value)
        {
            using MessageWriter writer = context.CreateReplyWriter("b");
            writer.WriteBool(value);
            context.Reply(writer.CreateMessage());
        }

        private void ReplyProperty(MethodContext context, string name)
        {
            using MessageWriter writer = context.CreateReplyWriter("v");
            if (name == "ShellVersion")
                writer.WriteVariant(VariantValue.String(_version));
            else if (name == "UserExtensionsEnabled")
                writer.WriteVariant(VariantValue.Bool(_account.AreExtensionsOn));
            else
                throw new InvalidOperationException("GNOME Shell has no property " + name + ".");

            context.Reply(writer.CreateMessage());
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

        private sealed class Extension
        {
            public Extension(string uuid, string folder)
            {
                Uuid = uuid;
                Folder = folder;
            }

            public string Uuid { get; }
            public string Folder { get; }
            public int State { get; set; } = INITIALIZED;
            public bool IsEnabled { get; set; }
            public string Error { get; set; } = string.Empty;
        }

        // The signature is null where the extension has no such method on the bus, and the error's name
        // null for what it threw rather than answered.
        private sealed class NodeAnswer
        {
            public string? Signature { get; set; }
            public JsonElement Value { get; set; }
            public string Error { get; set; } = string.Empty;
            public string? ErrorName { get; set; }
        }
    }
}
