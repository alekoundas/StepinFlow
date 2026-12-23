using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// The desktop's D-Bus service itself, before any session: who answers, which app is asking,
    /// and which interfaces it offers.
    /// </summary>
    internal static class DBusDesktop
    {
        public const string DBUS_SERVICE = "org.freedesktop.portal.Desktop";         // xdg-desktop-portal, which hands each call to GNOME's or KDE's own backend
        public const string DBUS_OBJECT_PATH = "/org/freedesktop/portal/desktop";    // The one object every call goes to
        private const string DBUS_REGISTRY = "org.freedesktop.host.portal.Registry"; // Tells the desktop which app is asking, so the permission is StepinFlow's
        private const string DBUS_PROPERTIES = "org.freedesktop.DBus.Properties";    // Reads the interfaces versions and what they can do

        private const string APP_ID = "com.AlexPs.Stepinflow"; // package.json's desktopName, the installed desktop file.


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>
        /// Registers the application id, so the permission is the apps (xdg-desktop-portal 1.19.4 on).
        /// It goes before any other call on the connection. 
        /// A desktop without it, or one that user refuses, still works, as for an app with no id.
        /// </summary>
        public static async Task RegisterAsync(DBusConnection connection)
        {
            try
            {

                MessageBuffer messageBuffer = RegisterMessage(connection);
                await connection.CallMethodAsync(messageBuffer);
                Console.Error.WriteLine("[RemoteDesktop] Registered as " + APP_ID + ".");
            }
            catch (DBusErrorReplyException ex)
            {
                Console.Error.WriteLine("[RemoteDesktop] The application id was not registered: " + ex.ErrorName + ": " + ex.ErrorMessage);
            }
        }

        /// <summary>0 when the interface or the property is missing.</summary>
        public static async Task<uint> ReadUInt32PropertyAsync(DBusConnection connection, string @interface, string property)
        {
            try
            {
                MessageBuffer messageBuffer = PropertyMessage(connection, @interface, property);
                VariantValue value = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadVariant(message));
                value = DBusReplies.Unwrap(value);
                if (value.Type == VariantValueType.UInt32)
                    return value.GetUInt32();
            }
            catch (DBusErrorReplyException ex)
            {
                Console.Error.WriteLine("[RemoteDesktop] " + @interface + "." + property + " could not be read: " + ex.ErrorMessage);
            }

            return 0;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The calls' messages: the header names the interface and the method, then the arguments
        // follow in the order of the method's signature.
        private static MessageBuffer RegisterMessage(DBusConnection connection)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_REGISTRY, "Register", "sa{sv}");
            writer.WriteString(APP_ID);
            ArrayStart options = writer.WriteDictionaryStart();
            writer.WriteDictionaryEnd(options);
            return writer.CreateMessage();
        }

        private static MessageBuffer PropertyMessage(DBusConnection connection, string @interface, string property)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_PROPERTIES, "Get", "ss");
            writer.WriteString(@interface);
            writer.WriteString(property);
            return writer.CreateMessage();
        }

        // Properties.Get's reply: the value, in a variant.
        private static VariantValue ReadVariant(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadVariantValue();
        }
    }
}
