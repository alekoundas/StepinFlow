using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>KWin's keyboard layouts, which KDE's own layout switcher in the panel goes through too.</summary>
    internal static class DBusKdeKeyboard
    {
        private const string DBUS_SERVICE = "org.kde.keyboard";
        private const string DBUS_OBJECT_PATH = "/Layouts";
        private const string DBUS_INTERFACE = "org.kde.KeyboardLayouts";


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Which of the keymap's layouts types, by its place in the keymap.</summary>
        public static async Task<uint> GetLayoutAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = GetLayoutMessage(connection);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadUInt32(message));
        }

        /// <summary>Has another of the keymap's layouts type, before it answers. False where the keymap has no such layout.</summary>
        public static async Task<bool> SetLayoutAsync(DBusConnection connection, uint layout)
        {
            MessageBuffer messageBuffer = SetLayoutMessage(connection, layout);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadBool(message));
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static MessageBuffer GetLayoutMessage(DBusConnection connection)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_INTERFACE, "getLayout");
            return writer.CreateMessage();
        }

        private static MessageBuffer SetLayoutMessage(DBusConnection connection, uint layout)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_INTERFACE, "setLayout", "u");
            writer.WriteUInt32(layout);
            return writer.CreateMessage();
        }

        private static uint ReadUInt32(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadUInt32();
        }

        private static bool ReadBool(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadBool();
        }
    }
}
