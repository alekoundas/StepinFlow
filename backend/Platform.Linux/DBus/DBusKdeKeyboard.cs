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

        /// <summary>Which of the keymap's layouts is active, by its place in the keymap.</summary>
        public static async Task<uint> GetLayoutAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = GetLayoutMessage(connection);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadUInt32(message));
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

        private static uint ReadUInt32(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadUInt32();
        }
    }
}
