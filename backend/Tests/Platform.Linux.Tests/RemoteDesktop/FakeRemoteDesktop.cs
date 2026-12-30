using System.Globalization;
using System.Runtime.InteropServices;
using Platform.Linux.DBus;
using Platform.Linux.Tests.Screen;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.RemoteDesktop
{
    /// <summary>
    /// Stands where the desktop's own service stands, xdg-desktop-portal, on a test's bus: it asks the
    /// person, shares the monitors and takes the presses, all for one session. It takes the next press while
    /// it still owes an answer, as the desktop does.
    /// </summary>
    internal sealed class FakeRemoteDesktop : IPathMethodHandler, IDisposable
    {
        public const string SESSION = "/org/freedesktop/portal/desktop/session/1_41/stepinflow";

        private const string DBUS_REMOTE_DESKTOP = "org.freedesktop.portal.RemoteDesktop";
        private const string DBUS_SCREEN_CAST = "org.freedesktop.portal.ScreenCast";
        private const string DBUS_REQUEST = "org.freedesktop.portal.Request";
        private const string DBUS_SESSION = "org.freedesktop.portal.Session";

        private readonly DBusConnection _connection;
        private readonly Lock _lock = new Lock();
        private readonly List<string> _asked = new List<string>();
        private readonly List<string> _closed = new List<string>();
        private readonly List<string> _presses = new List<string>();
        private readonly TaskCompletionSource _asking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        private FakeRemoteDesktop(string busAddress)
        {
            _connection = new DBusConnection(busAddress);
        }

        /// <summary>The versions of its two interfaces: 0 where the desktop has nothing behind one.</summary>
        public uint RemoteDesktopVersion { get; set; } = 2;
        public uint ScreenCastVersion { get; set; } = 5;

        /// <summary>How it can give the pointer, added up: 1 not at all, 2 painted on the image, 4 beside it.</summary>
        public uint CursorModes { get; set; } = 7;

        /// <summary>False for one before 1.19.4, which cannot be told which program is asking.</summary>
        public bool TakesProgramIds { get; set; } = true;

        /// <summary>The dialog's answer: 0 is allowed, 1 refused, and 2 ended another way.</summary>
        public uint Answer { get; set; }

        /// <summary>What the dialog waits for. On something that never ends, nobody answers it.</summary>
        public Task PersonAnswersAfter { get; set; } = Task.CompletedTask;

        /// <summary>Done once its dialog is up, waiting for the person, and StepinFlow knows.</summary>
        public Task Asking
        {
            get { return _asking.Task; }
        }

        /// <summary>What the person allows, added up: 1 is the keyboard, 2 the mouse.</summary>
        public uint Devices { get; set; } = 3;

        /// <summary>What stands in for the dialog next time.</summary>
        public string NewToken { get; set; } = "for-next-time";

        /// <summary>The monitors they share, and what those are shared through. Null where there is no PipeWire.</summary>
        public List<FakeMonitor> Monitors { get; } = new List<FakeMonitor>();
        public TestPipeWire? PipeWire { get; set; }

        /// <summary>What its answers to the presses wait for. On something that never ends it is stuck.</summary>
        public Task AnswersAfter { get; set; } = Task.CompletedTask;

        public bool IsRefusing { get; set; }

        public string Path
        {
            get { return "/org/freedesktop/portal/desktop"; }
        }

        // The session's own and each request's.
        public bool HandlesChildPaths
        {
            get { return true; }
        }

        public static async Task<FakeRemoteDesktop> StartAsync(string busAddress)
        {
            FakeRemoteDesktop desktop = new FakeRemoteDesktop(busAddress);
            await desktop._connection.ConnectAsync();
            desktop._connection.AddMethodHandler(desktop);
            await desktop._connection.RequestNameAsync("org.freedesktop.portal.Desktop", RequestNameOptions.None);

            // Off the thread that reads the connection, which a test asking StepinFlow would block.
            await Task.Yield();
            return desktop;
        }

        /// <summary>What it was asked for but the presses, each with what was named.</summary>
        public List<string> Asked()
        {
            lock (_lock)
                return _asked.ToList();
        }

        /// <summary>What StepinFlow closed itself: "the dialog" or "the session".</summary>
        public List<string> Closed()
        {
            lock (_lock)
                return _closed.ToList();
        }

        /// <summary>The session's presses that came, each as its method and arguments.</summary>
        public List<string> Presses()
        {
            lock (_lock)
                return _presses.ToList();
        }

        /// <summary>As someone does from the desktop's top bar, or the lock of the screen.</summary>
        public void EndSession()
        {
            using MessageWriter writer = _connection.GetMessageWriter();
            writer.WriteSignalHeader(null, SESSION, DBUS_SESSION, "Closed", "a{sv}");
            writer.WriteDictionary(new Dictionary<string, VariantValue>());
            _connection.TrySendMessage(writer.CreateMessage());
        }

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            Reader arguments = context.Request.GetBodyReader();
            string method = context.Request.MemberAsString ?? string.Empty;

            switch (method)
            {
                case "Register":
                    Keep($"Register {arguments.ReadString()}");
                    if (TakesProgramIds)
                        ReplyDone(context);
                    else
                        context.ReplyUnknownMethodError();
                    break;

                case "Get":
                    ReplyProperty(context, arguments.ReadString(), arguments.ReadString());
                    break;

                case "Close":
                    lock (_lock)
                        _closed.Add(context.Request.PathAsString == SESSION ? "the session" : "the dialog");
                    break;

                case "CreateSession":
                    Dictionary<string, VariantValue> created = new Dictionary<string, VariantValue> { { "session_handle", VariantValue.String(SESSION) } };
                    ReplyRequest(context, method, arguments.ReadDictionaryOfStringToVariantValue(), Task.CompletedTask, 0, created);
                    break;

                case "SelectDevices":
                case "SelectSources":
                    if (IsOfSession(context, ref arguments))
                        ReplyRequest(context, method, arguments.ReadDictionaryOfStringToVariantValue(), Task.CompletedTask, 0, new Dictionary<string, VariantValue>());
                    break;

                // Between them is the window its dialog is to be over, which StepinFlow does not say.
                case "Start":
                    if (!IsOfSession(context, ref arguments))
                        break;

                    arguments.ReadString();
                    ReplyRequest(context, method, arguments.ReadDictionaryOfStringToVariantValue(), PersonAnswersAfter, Answer, Allowed());
                    break;

                case "OpenPipeWireRemote":
                    Keep(method);
                    if (PipeWire == null)
                        context.ReplyError("org.freedesktop.portal.Error.Failed", "There is no PipeWire here.");
                    else
                        ReplyConnection(context, PipeWire.Connect());
                    break;

                default:
                    if (IsOfSession(context, ref arguments))
                        TakePress(context, method, ref arguments);
                    break;
            }

            return ValueTask.CompletedTask;
        }

        public void Dispose()
        {
            _connection.Dispose();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Keep(string asked)
        {
            lock (_lock)
                _asked.Add(asked);
        }

        private static bool IsOfSession(MethodContext context, ref Reader arguments)
        {
            if (arguments.ReadObjectPathAsString() == SESSION)
                return true;

            context.ReplyError("org.freedesktop.DBus.Error.AccessDenied", "Invalid session");
            return false;
        }

        private static void ReplyDone(MethodContext context)
        {
            using MessageWriter writer = context.CreateReplyWriter(null);
            context.Reply(writer.CreateMessage());
        }

        // Its own end of the connection is closed once the message is sent.
        private static void ReplyConnection(MethodContext context, SafeHandle connection)
        {
            using MessageWriter writer = context.CreateReplyWriter("h");
            writer.WriteHandle(connection);
            context.Reply(writer.CreateMessage());
        }

        private void ReplyProperty(MethodContext context, string dbusInterface, string property)
        {
            uint? value = null;
            if (property == "AvailableCursorModes")
                value = CursorModes;
            else if (dbusInterface == DBUS_REMOTE_DESKTOP)
                value = RemoteDesktopVersion;
            else if (dbusInterface == DBUS_SCREEN_CAST)
                value = ScreenCastVersion;

            using MessageWriter writer = context.CreateReplyWriter("v");
            writer.WriteVariant(VariantValue.UInt32(value ?? 0));
            context.Reply(writer.CreateMessage());
        }

        // Answered at once with the request's own path, and there with a signal, which can come first.
        private void ReplyRequest(MethodContext context, string method, Dictionary<string, VariantValue> options, Task answeredAfter, uint answer, Dictionary<string, VariantValue> results)
        {
            IEnumerable<string> named = options.Where(x => !x.Key.EndsWith("handle_token", StringComparison.Ordinal))
                .OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => $" {x.Key}={TextOf(x.Value)}");
            Keep(method + string.Concat(named));

            string caller = context.Request.SenderAsString!.TrimStart(':').Replace('.', '_');
            string request = $"{Path}/request/{caller}/{DBusReplies.ReadText(options, "handle_token")}";
            if (answeredAfter.IsCompleted)
                Respond(request, answer, results);
            else
                _ = RespondAsync(request, answeredAfter, results);

            using MessageWriter writer = context.CreateReplyWriter("o");
            writer.WriteObjectPath(request);
            context.Reply(writer.CreateMessage());

            if (!answeredAfter.IsCompleted)
                _ = TellAskingAsync();
        }

        // The bus passes messages on in order, so its answer to this one comes after that reply is through.
        private async Task TellAskingAsync()
        {
            await _connection.ListServicesAsync();
            _asking.TrySetResult();
        }

        private async Task RespondAsync(string request, Task answeredAfter, Dictionary<string, VariantValue> results)
        {
            await answeredAfter;
            Respond(request, Answer, results);
        }

        private void Respond(string request, uint answer, Dictionary<string, VariantValue> results)
        {
            using MessageWriter writer = _connection.GetMessageWriter();
            writer.WriteSignalHeader(null, request, DBUS_REQUEST, "Response", "ua{sv}");
            writer.WriteUInt32(answer);
            writer.WriteDictionary(results);
            _connection.TrySendMessage(writer.CreateMessage());
        }

        private Dictionary<string, VariantValue> Allowed()
        {
            return new Dictionary<string, VariantValue>
            {
                { "devices", VariantValue.UInt32(Devices) },
                { "restore_token", VariantValue.String(NewToken) },
                { "streams", VariantValue.ArrayOfVariant(Monitors.Select(Described).ToArray()) },
            };
        }

        // The monitor's node, with its place and size where the desktop says them.
        private static VariantValue Described(FakeMonitor monitor)
        {
            Dict<string, VariantValue> said = new Dict<string, VariantValue>();
            if (monitor.Position.HasValue)
                said["position"] = VariantValue.Struct(VariantValue.Int32(monitor.Position.Value.X), VariantValue.Int32(monitor.Position.Value.Y));
            if (monitor.Size.HasValue)
                said["size"] = VariantValue.Struct(VariantValue.Int32(monitor.Size.Value.Width), VariantValue.Int32(monitor.Size.Value.Height));

            return VariantValue.Struct(VariantValue.UInt32(monitor.NodeId), said.AsVariantValue());
        }

        private static string TextOf(VariantValue value)
        {
            VariantValue inside = DBusReplies.Unwrap(value);
            switch (inside.Type)
            {
                case VariantValueType.UInt32:
                    return inside.GetUInt32().ToString(CultureInfo.InvariantCulture);
                case VariantValueType.Bool:
                    return inside.GetBool() ? "yes" : "no";
                default:
                    return inside.GetString();
            }
        }

        private void TakePress(MethodContext context, string method, ref Reader arguments)
        {
            arguments.ReadDictionaryOfStringToVariantValue();
            lock (_lock)
                _presses.Add(method + ReadArguments(method, ref arguments));

            context.DisposesAsynchronously = true;
            _ = AnswerAsync(context);
        }

        private static string ReadArguments(string method, ref Reader arguments)
        {
            switch (method)
            {
                case "NotifyPointerMotionAbsolute":
                    return $" {arguments.ReadUInt32()} {arguments.ReadDouble()} {arguments.ReadDouble()}";

                case "NotifyPointerAxisDiscrete":
                    return $" {arguments.ReadUInt32()} {arguments.ReadInt32()}";

                default:
                    return $" {arguments.ReadInt32()} {arguments.ReadUInt32()}";
            }
        }

        private async Task AnswerAsync(MethodContext context)
        {
            using (context)
            {
                await AnswersAfter;

                if (IsRefusing)
                {
                    context.ReplyError("org.freedesktop.DBus.Error.AccessDenied", "Refused, as asked.");
                    return;
                }

                ReplyDone(context);
            }
        }
    }
}
