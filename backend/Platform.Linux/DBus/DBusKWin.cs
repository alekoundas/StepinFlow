using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// The scripts KWin, KDE's window manager, executes for other programs, and what StepinFlow's
    /// own one calls back.
    /// </summary>
    internal static class DBusKWin
    {
        public const string CALLBACK_PATH = "/com/AlexPs/Stepinflow/Windows"; // Where kwin-windows.js calls StepinFlow
        public const string CALLBACK_METHOD = "Next";

        private const string DBUS_SERVICE = "org.kde.KWin";
        private const string DBUS_OBJECT_PATH = "/Scripting";
        private const string DBUS_INTERFACE = "org.kde.kwin.Scripting";


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>False when KWin has a script of that name already.</summary>
        public static async Task<bool> LoadScriptAsync(DBusConnection connection, string file, string name)
        {
            MessageBuffer messageBuffer = LoadMessage(connection, file, name);
            int id = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadInt32(message));
            return id >= 0;
        }

        /// <summary>Has KWin execute what was loaded. It answers first and reads the script's file after.</summary>
        public static async Task StartScriptsAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = StartMessage(connection);
            await connection.CallMethodAsync(messageBuffer);
        }

        /// <summary>Has KWin drop the script, without waiting for it.</summary>
        public static void UnloadScript(DBusConnection connection, string name)
        {
            MessageBuffer messageBuffer = UnloadMessage(connection, name);
            connection.TrySendMessage(messageBuffer);
        }

        /// <summary>What the script's call says, what came of what it was last asked.</summary>
        public static string ReadCall(MethodContext call)
        {
            Reader reader = call.Request.GetBodyReader();
            return reader.ReadString();
        }

        /// <summary>Answers the script's call with what it is to do next.</summary>
        public static void Answer(MethodContext call, string request)
        {
            using MessageWriter writer = call.CreateReplyWriter("s");
            writer.WriteString(request);
            call.Reply(writer.CreateMessage());
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The calls' messages: the header names the interface and the method, then the arguments
        // follow in the order of the method's signature.
        private static MessageBuffer LoadMessage(DBusConnection connection, string file, string name)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_INTERFACE, "loadScript", "ss");
            writer.WriteString(file);
            writer.WriteString(name);
            return writer.CreateMessage();
        }

        // Every script loaded and not started yet. One alone has an id that two scripts can share.
        private static MessageBuffer StartMessage(DBusConnection connection)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_INTERFACE, "start");
            return writer.CreateMessage();
        }

        private static MessageBuffer UnloadMessage(DBusConnection connection, string name)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_INTERFACE, "unloadScript", "s", MessageFlags.NoReplyExpected);
            writer.WriteString(name);
            return writer.CreateMessage();
        }

        private static int ReadInt32(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadInt32();
        }
    }
}
