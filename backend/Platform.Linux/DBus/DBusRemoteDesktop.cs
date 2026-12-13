using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// The desktop RemoteDesktop interface: the session, its permission dialog, and the presses.
    /// </summary>
    internal static class DBusRemoteDesktop
    {
        public const string DBUS_INTERFACE = "org.freedesktop.portal.RemoteDesktop"; // The session, the permission dialog, and the mouse and keyboard

        public const uint DEVICE_KEYBOARD = 1;
        public const uint DEVICE_POINTER = 2;

        private const uint PERSIST_UNTIL_REVOKED = 2;
        private const uint PRESSED = 1;
        private const uint RELEASED = 0;
        private const uint AXIS_VERTICAL = 0;
        private const uint AXIS_HORIZONTAL = 1;


        // ================================================================
        // Public methods: the session
        // ================================================================

        /// <summary>The new session handle.</summary>
        public static async Task<string> CreateSessionAsync(DBusConnection connection, CancellationToken ct)
        {
            string token = DBusRequest.NewToken();
            Dictionary<string, VariantValue> created = await DBusRequest.CallAsync(connection, token, CreateSessionMessage(connection, token, DBusRequest.NewToken()), ct);

            return DBusReplies.ReadText(created, "session_handle");
        }

        /// <summary>
        /// Asks for the keyboard and the mouse, kept until the person revokes them. 
        /// ScreenCast persistence goes here, for the whole session, never on SelectSources.
        /// </summary>
        public static async Task SelectDevicesAsync(DBusConnection connection, string session, string restoreToken, CancellationToken ct)
        {
            string token = DBusRequest.NewToken();
            await DBusRequest.CallAsync(connection, token, SelectDevicesMessage(connection, session, token, restoreToken), ct);
        }

        /// <summary>The dialog, unless a restore token stands in for it. Answers with the devices, the streams and the next restore token.</summary>
        public static async Task<Dictionary<string, VariantValue>> StartAsync(DBusConnection connection, string session, CancellationToken ct)
        {
            string token = DBusRequest.NewToken();
            return await DBusRequest.CallAsync(connection, token, StartMessage(connection, session, token), ct);
        }


        // ================================================================
        // Public methods: the presses, done when the desktop answers
        // ================================================================

        /// <summary>A point on a monitor stream, by its PipeWire node.</summary>
        public static async Task MovePointerAsync(DBusConnection connection, string session, uint nodeId, PointF onStream)
        {
            await connection.CallMethodAsync(MovePointerMessage(connection, session, nodeId, onStream));
        }

        public static async Task PressButtonAsync(DBusConnection connection, string session, int button, bool isDown)
        {
            await connection.CallMethodAsync(PressMessage(connection, session, "NotifyPointerButton", button, isDown));
        }

        /// <summary>Whole steps of the wheel: positive is down or right.</summary>
        public static async Task ScrollAsync(DBusConnection connection, string session, bool isHorizontal, int steps)
        {
            await connection.CallMethodAsync(ScrollMessage(connection, session, isHorizontal, steps));
        }

        public static async Task PressKeyAsync(DBusConnection connection, string session, int keycode, bool isDown)
        {
            await connection.CallMethodAsync(PressMessage(connection, session, "NotifyKeyboardKeycode", keycode, isDown));
        }

        public static async Task PressKeysymAsync(DBusConnection connection, string session, int keysym, bool isDown)
        {
            await connection.CallMethodAsync(PressMessage(connection, session, "NotifyKeyboardKeysym", keysym, isDown));
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The call messages: the header names the interface and the method, then the arguments
        // follow in the order of the method's signature.
        private static MessageBuffer CreateSessionMessage(DBusConnection connection, string token, string sessionToken)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, DBusDesktop.DBUS_OBJECT_PATH, DBUS_INTERFACE, "CreateSession", "a{sv}");
            writer.WriteDictionary(new Dictionary<string, VariantValue>
            {
                ["handle_token"] = VariantValue.String(token),
                ["session_handle_token"] = VariantValue.String(sessionToken),
            });
            return writer.CreateMessage();
        }

        private static MessageBuffer SelectDevicesMessage(DBusConnection connection, string session, string token, string restoreToken)
        {
            Dictionary<string, VariantValue> options = new Dictionary<string, VariantValue>
            {
                ["handle_token"] = VariantValue.String(token),
                ["types"] = VariantValue.UInt32(DEVICE_KEYBOARD | DEVICE_POINTER),
                ["persist_mode"] = VariantValue.UInt32(PERSIST_UNTIL_REVOKED),
            };
            if (restoreToken.Length > 0)
                options["restore_token"] = VariantValue.String(restoreToken);

            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, DBusDesktop.DBUS_OBJECT_PATH, DBUS_INTERFACE, "SelectDevices", "oa{sv}");
            writer.WriteObjectPath(session);
            writer.WriteDictionary(options);
            return writer.CreateMessage();
        }

        private static MessageBuffer StartMessage(DBusConnection connection, string session, string token)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, DBusDesktop.DBUS_OBJECT_PATH, DBUS_INTERFACE, "Start", "osa{sv}");
            writer.WriteObjectPath(session);
            writer.WriteString(string.Empty);
            writer.WriteDictionary(new Dictionary<string, VariantValue>
            {
                ["handle_token"] = VariantValue.String(token),
            });
            return writer.CreateMessage();
        }

        private static MessageBuffer MovePointerMessage(DBusConnection connection, string session, uint nodeId, PointF onStream)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, DBusDesktop.DBUS_OBJECT_PATH, DBUS_INTERFACE, "NotifyPointerMotionAbsolute", "oa{sv}udd");
            writer.WriteObjectPath(session);
            ArrayStart options = writer.WriteDictionaryStart();
            writer.WriteDictionaryEnd(options);
            writer.WriteUInt32(nodeId);
            writer.WriteDouble(onStream.X);
            writer.WriteDouble(onStream.Y);
            return writer.CreateMessage();
        }

        private static MessageBuffer ScrollMessage(DBusConnection connection, string session, bool isHorizontal, int steps)
        {
            uint axis = AXIS_VERTICAL;
            if (isHorizontal)
                axis = AXIS_HORIZONTAL;

            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, DBusDesktop.DBUS_OBJECT_PATH, DBUS_INTERFACE, "NotifyPointerAxisDiscrete", "oa{sv}ui");
            writer.WriteObjectPath(session);
            ArrayStart options = writer.WriteDictionaryStart();
            writer.WriteDictionaryEnd(options);
            writer.WriteUInt32(axis);
            writer.WriteInt32(steps);
            return writer.CreateMessage();
        }

        // A button, keycode or keysym going down or up: the three take the same arguments.
        private static MessageBuffer PressMessage(DBusConnection connection, string session, string member, int code, bool isDown)
        {
            uint state = RELEASED;
            if (isDown)
                state = PRESSED;

            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, DBusDesktop.DBUS_OBJECT_PATH, DBUS_INTERFACE, member, "oa{sv}iu");
            writer.WriteObjectPath(session);
            ArrayStart options = writer.WriteDictionaryStart();
            writer.WriteDictionaryEnd(options);
            writer.WriteInt32(code);
            writer.WriteUInt32(state);
            return writer.CreateMessage();
        }
    }
}
