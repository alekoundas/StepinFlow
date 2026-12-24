using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.RemoteDesktop
{
    /// <summary>
    /// Stands where the desktop's RemoteDesktop service stands, on a test's bus, for the presses of one
    /// session. It takes the next press while it still owes an answer, as the desktop does.
    /// </summary>
    public sealed class FakeRemoteDesktop : IPathMethodHandler, IDisposable
    {
        public const string SESSION = "/org/freedesktop/portal/desktop/session/1_41/stepinflow";

        private readonly DBusConnection _connection;
        private readonly Lock _lock = new Lock();
        private readonly List<string> _presses = new List<string>();

        private FakeRemoteDesktop(string busAddress)
        {
            _connection = new DBusConnection(busAddress);
        }

        /// <summary>What its answers wait for. On something that never ends it is stuck.</summary>
        public Task AnswersAfter { get; set; } = Task.CompletedTask;

        public bool IsRefusing { get; set; }

        public string Path
        {
            get { return "/org/freedesktop/portal/desktop"; }
        }

        public bool HandlesChildPaths
        {
            get { return false; }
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

        /// <summary>The session's presses that came, each as its method and arguments.</summary>
        public List<string> Presses()
        {
            lock (_lock)
                return _presses.ToList();
        }

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            Reader arguments = context.Request.GetBodyReader();
            if (arguments.ReadObjectPathAsString() != SESSION)
            {
                context.ReplyError("org.freedesktop.DBus.Error.AccessDenied", "Invalid session");
                return ValueTask.CompletedTask;
            }

            arguments.ReadDictionaryOfStringToVariantValue();
            lock (_lock)
                _presses.Add(context.Request.MemberAsString + ReadArguments(context.Request.MemberAsString, ref arguments));

            context.DisposesAsynchronously = true;
            _ = AnswerAsync(context);
            return ValueTask.CompletedTask;
        }

        public void Dispose()
        {
            _connection.Dispose();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static string ReadArguments(string? method, ref Reader arguments)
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

                using MessageWriter writer = context.CreateReplyWriter(null);
                context.Reply(writer.CreateMessage());
            }
        }
    }
}
