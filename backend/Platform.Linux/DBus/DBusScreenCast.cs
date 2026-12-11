using Microsoft.Win32.SafeHandles;
using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// The desktop ScreenCast interface: which monitors the session shares, and the PipeWire
    /// connection their images come through.
    /// </summary>
    internal static class DBusScreenCast
    {
        public const string DBUS_INTERFACE = "org.freedesktop.portal.ScreenCast"; // The monitors to share, and the PipeWire connection their images come through

        public const uint CURSOR_HIDDEN = 1;
        public const uint CURSOR_METADATA = 4;

        private const uint SOURCE_MONITOR = 1;


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Asks for every monitor the person picks.</summary>
        public static async Task SelectSourcesAsync(DBusConnection connection, string session, uint cursorMode, CancellationToken ct)
        {
            string token = DBusRequest.NewToken();
            await DBusRequest.CallAsync(connection, token, SelectSourcesMessage(connection, session, token, cursorMode), ct);
        }

        /// <summary>The descriptor PipeWire's streams are received through; the caller closes it.</summary>
        public static Task<SafeFileHandle> OpenPipeWireRemoteAsync(DBusConnection connection, string session)
        {
            return connection.CallMethodAsync(OpenPipeWireRemoteMessage(connection, session), (Message message, object? state) => ReadPipeWire(message));
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The calls messages: the header names the interface and the method, then the arguments
        // follow in the order of the method's signature.
        private static MessageBuffer SelectSourcesMessage(DBusConnection connection, string session, string token, uint cursorMode)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, DBusDesktop.DBUS_OBJECT_PATH, DBUS_INTERFACE, "SelectSources", "oa{sv}");
            writer.WriteObjectPath(session);
            writer.WriteDictionary(new Dictionary<string, VariantValue>
            {
                ["handle_token"] = VariantValue.String(token),
                ["types"] = VariantValue.UInt32(SOURCE_MONITOR),
                ["multiple"] = VariantValue.Bool(true),
                ["cursor_mode"] = VariantValue.UInt32(cursorMode),
            });
            return writer.CreateMessage();
        }

        private static MessageBuffer OpenPipeWireRemoteMessage(DBusConnection connection, string session)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, DBusDesktop.DBUS_OBJECT_PATH, DBUS_INTERFACE, "OpenPipeWireRemote", "oa{sv}");
            writer.WriteObjectPath(session);
            ArrayStart options = writer.WriteDictionaryStart();
            writer.WriteDictionaryEnd(options);
            return writer.CreateMessage();
        }

        // OpenPipeWireRemote reply: a file descriptor, which D-Bus passes beside the message.
        private static SafeFileHandle ReadPipeWire(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadHandle<SafeFileHandle>();
        }
    }
}
