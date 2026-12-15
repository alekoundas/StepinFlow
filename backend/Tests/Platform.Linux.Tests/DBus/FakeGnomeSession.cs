using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.DBus
{
    /// <summary>
    /// Stands where GNOME's session manager stands, on a test's bus: the programs that asked it not
    /// to sign out or sleep, each an object of its own.
    /// </summary>
    public sealed class FakeGnomeSession : IPathMethodHandler, IDisposable
    {
        private readonly DBusConnection _connection;
        private readonly Dictionary<string, Program> _programs = new Dictionary<string, Program>();

        private FakeGnomeSession(string busAddress)
        {
            _connection = new DBusConnection(busAddress);
        }

        public string Path
        {
            get { return "/org/gnome/SessionManager"; }
        }

        // The programs' objects are under it.
        public bool HandlesChildPaths
        {
            get { return true; }
        }

        public static async Task<FakeGnomeSession> StartAsync(string busAddress)
        {
            FakeGnomeSession gnome = new FakeGnomeSession(busAddress);
            await gnome._connection.ConnectAsync();
            gnome._connection.AddMethodHandler(gnome);
            await gnome._connection.RequestNameAsync("org.gnome.SessionManager", RequestNameOptions.None);

            return gnome;
        }

        /// <summary>The flags say what it asked not to happen: 1 signing out, 4 sleeping, 8 going idle.</summary>
        public void Inhibit(string appId, string reason, uint flags)
        {
            _programs.Add($"{Path}/Inhibitor{_programs.Count + 1}", new Program(appId, reason, flags));
        }

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            string path = context.Request.PathAsString ?? string.Empty;
            string method = context.Request.MemberAsString ?? string.Empty;

            if (path == Path && method == "GetInhibitors")
            {
                using MessageWriter writer = context.CreateReplyWriter("ao");
                writer.WriteArray(_programs.Keys.Select(x => new ObjectPath(x)).ToArray());
                context.Reply(writer.CreateMessage());
            }
            else if (_programs.TryGetValue(path, out Program? program) && method == "GetFlags")
            {
                using MessageWriter writer = context.CreateReplyWriter("u");
                writer.WriteUInt32(program.Flags);
                context.Reply(writer.CreateMessage());
            }
            else if (program != null && method == "GetAppId")
            {
                ReplyText(context, program.AppId);
            }
            else if (program != null && method == "GetReason")
            {
                ReplyText(context, program.Reason);
            }
            else
            {
                context.ReplyUnknownMethodError();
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

        private static void ReplyText(MethodContext context, string text)
        {
            using MessageWriter writer = context.CreateReplyWriter("s");
            writer.WriteString(text);
            context.Reply(writer.CreateMessage());
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed record Program(string AppId, string Reason, uint Flags);
    }
}
