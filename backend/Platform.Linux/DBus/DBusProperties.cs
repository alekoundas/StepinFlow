using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>The interface every D-Bus service has for reading, setting and watching its properties.</summary>
    internal static class DBusProperties
    {
        private const string DBUS_INTERFACE = "org.freedesktop.DBus.Properties";


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Throws where the service has no such property.</summary>
        public static async Task<VariantValue> GetAsync(DBusConnection connection, string service, string path, string @interface, string property)
        {
            MessageBuffer messageBuffer = GetMessage(connection, service, path, @interface, property);
            VariantValue value = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadValue(message));
            return DBusReplies.Unwrap(value);
        }

        /// <summary>All of the interface's, by name.</summary>
        public static async Task<Dictionary<string, VariantValue>> GetAllAsync(DBusConnection connection, string service, string path, string @interface)
        {
            MessageBuffer messageBuffer = GetAllMessage(connection, service, path, @interface);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadValues(message));
        }

        public static async Task SetAsync(DBusConnection connection, string service, string path, string @interface, string property, VariantValue value)
        {
            MessageBuffer messageBuffer = SetMessage(connection, service, path, @interface, property, value);
            await connection.CallMethodAsync(messageBuffer);
        }

        /// <summary>Calls onChanged with the property's value each time it changes, on the connection's thread.</summary>
        public static async Task<IDisposable> WatchAsync(DBusConnection connection, string service, string path, string @interface, string property, Action<VariantValue> onChanged)
        {
            return await connection.WatchPropertiesChangedAsync(service, path, @interface,
                (Message message, object? state) => ReadChange(message, property),
                (Notification<VariantValue?> notification) =>
                {
                    if (notification.HasValue && notification.Value is VariantValue value)
                        onChanged(value);
                },
                ObserverFlags.None,
                emitOnCapturedContext: false);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The calls' messages: the header names the interface and the method, then the arguments
        // follow in the order of the method's signature.
        private static MessageBuffer GetMessage(DBusConnection connection, string service, string path, string @interface, string property)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(service, path, DBUS_INTERFACE, "Get", "ss");
            writer.WriteString(@interface);
            writer.WriteString(property);
            return writer.CreateMessage();
        }

        private static MessageBuffer GetAllMessage(DBusConnection connection, string service, string path, string @interface)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(service, path, DBUS_INTERFACE, "GetAll", "s");
            writer.WriteString(@interface);
            return writer.CreateMessage();
        }

        private static MessageBuffer SetMessage(DBusConnection connection, string service, string path, string @interface, string property, VariantValue value)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(service, path, DBUS_INTERFACE, "Set", "ssv");
            writer.WriteString(@interface);
            writer.WriteString(property);
            writer.WriteVariant(value);
            return writer.CreateMessage();
        }

        private static VariantValue ReadValue(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadVariantValue();
        }

        private static Dictionary<string, VariantValue> ReadValues(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadDictionaryOfStringToVariantValue();
        }

        // PropertiesChanged's (sa{sv}as): the interface, what changed to what, and what changed without
        // saying to what. Null when the property is not among them.
        private static VariantValue? ReadChange(Message message, string property)
        {
            Reader reader = message.GetBodyReader();
            reader.ReadString();

            Dictionary<string, VariantValue> changed = reader.ReadDictionaryOfStringToVariantValue();
            if (!changed.TryGetValue(property, out VariantValue value))
                return null;

            return DBusReplies.Unwrap(value);
        }
    }
}
