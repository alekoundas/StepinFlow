using Platform.Linux.Models;
using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// GNOME's session manager, which a program asks not to sign out or sleep while it is busy. It
    /// asks logind the same for all of them, in its own name, so only here is the program known.
    /// </summary>
    internal static class DBusGnomeSession
    {
        /// <summary>The reason it gives logind, whichever program it asks for.</summary>
        public const string REASON = "user session inhibited";

        private const string DBUS_SERVICE = "org.gnome.SessionManager";
        private const string DBUS_OBJECT_PATH = "/org/gnome/SessionManager";
        private const string DBUS_INTERFACE = "org.gnome.SessionManager";
        private const string DBUS_INHIBITOR = "org.gnome.SessionManager.Inhibitor"; // One program's wish, an object of its own

        // What a program asks not to happen. A shutdown signs the person out.
        private const uint SIGNING_OUT = 1;
        private const uint SLEEPING = 4;


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>The programs holding back logind's SLEEP or SHUTDOWN.</summary>
        public static async Task<List<PowerBlocker>> ListBlockersAsync(DBusConnection connection, string what)
        {
            uint asked = SIGNING_OUT;
            if (what == DBusLogind.SLEEP)
                asked = SLEEPING;

            MessageBuffer messageBuffer = CallMessage(connection, DBUS_OBJECT_PATH, DBUS_INTERFACE, "GetInhibitors");
            List<string> inhibitors = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadPaths(message));

            List<PowerBlocker> blockers = new List<PowerBlocker>();
            foreach (string inhibitor in inhibitors)
            {
                messageBuffer = CallMessage(connection, inhibitor, DBUS_INHIBITOR, "GetFlags");
                uint flags = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadUInt32(message));
                if ((flags & asked) == 0)
                    continue;

                messageBuffer = CallMessage(connection, inhibitor, DBUS_INHIBITOR, "GetAppId");
                string program = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadText(message));
                messageBuffer = CallMessage(connection, inhibitor, DBUS_INHIBITOR, "GetReason");
                string reason = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadText(message));

                blockers.Add(new PowerBlocker { Program = program, Reason = reason });
            }

            return blockers;
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static MessageBuffer CallMessage(DBusConnection connection, string path, string @interface, string method)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, path, @interface, method);
            return writer.CreateMessage();
        }

        private static List<string> ReadPaths(Message message)
        {
            List<string> paths = new List<string>();

            Reader reader = message.GetBodyReader();
            ArrayEnd end = reader.ReadArrayStart(DBusType.ObjectPath);
            while (reader.HasNext(end))
                paths.Add(reader.ReadObjectPathAsString());

            return paths;
        }

        private static uint ReadUInt32(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadUInt32();
        }

        private static string ReadText(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadString();
        }
    }
}
