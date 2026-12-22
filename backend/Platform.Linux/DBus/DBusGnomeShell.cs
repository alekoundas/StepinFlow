using Platform.Linux.Models;
using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// GNOME Shell, GNOME's window manager: the extensions it has, and StepinFlow's own one among
    /// them, which answers on GNOME Shell's name.
    /// </summary>
    internal static class DBusGnomeShell
    {
        private const string DBUS_SERVICE = "org.gnome.Shell";
        private const string DBUS_OBJECT_PATH = "/org/gnome/Shell";
        private const string DBUS_EXTENSIONS = "org.gnome.Shell.Extensions";
        private const string DBUS_PROPERTIES = "org.freedesktop.DBus.Properties";
        private const string DBUS_WINDOWS_PATH = "/com/AlexPs/Stepinflow/Windows"; // Where extension.js answers StepinFlow
        private const string DBUS_WINDOWS = "com.AlexPs.Stepinflow.Windows";
        private const string DBUS_KEYBOARD_PATH = "/com/AlexPs/Stepinflow/Keyboard"; // Where extension.js switches layouts for StepinFlow
        private const string DBUS_KEYBOARD = "com.AlexPs.Stepinflow.Keyboard";

        // Where an extension stands, by GNOME Shell's numbers.
        private const int ACTIVE = 1;
        private const int FAILED = 3;
        private const int OUT_OF_DATE = 4;


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Has StepinFlow's extension do one thing, and what came of it.</summary>
        public static async Task<string> AskWindowsAsync(DBusConnection connection, string request)
        {
            MessageBuffer messageBuffer = CallMessage(connection, DBUS_WINDOWS_PATH, DBUS_WINDOWS, "Ask", request);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadText(message));
        }

        /// <summary>Whether GNOME Shell refused because StepinFlow's extension is not there to answer.</summary>
        public static bool IsNotThere(DBusErrorReplyException refusal)
        {
            return refusal.ErrorName == "org.freedesktop.DBus.Error.UnknownMethod";
        }

        /// <summary>Which of the keymap's layouts types, by its place in the keymap.</summary>
        public static async Task<uint> GetLayoutAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = GetLayoutMessage(connection);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadUInt32(message));
        }

        /// <summary>Has another of the keymap's layouts type. The extension answers once it does.</summary>
        public static async Task SetLayoutAsync(DBusConnection connection, uint layout)
        {
            MessageBuffer messageBuffer = SetLayoutMessage(connection, layout);
            await connection.CallMethodAsync(messageBuffer);
        }

        /// <summary>Null when GNOME Shell does not know it: it looks for new ones only as it starts.</summary>
        public static async Task<GnomeExtensionInfo?> GetExtensionAsync(DBusConnection connection, string uuid)
        {
            MessageBuffer messageBuffer = CallMessage(connection, DBUS_OBJECT_PATH, DBUS_EXTENSIONS, "GetExtensionInfo", uuid);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadExtension(message));
        }

        /// <summary>Turns it on. GNOME Shell answers first and loads it after. False when it does not know it.</summary>
        public static async Task<bool> EnableExtensionAsync(DBusConnection connection, string uuid)
        {
            MessageBuffer messageBuffer = CallMessage(connection, DBUS_OBJECT_PATH, DBUS_EXTENSIONS, "EnableExtension", uuid);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadBool(message));
        }

        /// <summary>Unloads it and deletes its folder. False when GNOME Shell does not know it.</summary>
        public static async Task<bool> UninstallExtensionAsync(DBusConnection connection, string uuid)
        {
            MessageBuffer messageBuffer = CallMessage(connection, DBUS_OBJECT_PATH, DBUS_EXTENSIONS, "UninstallExtension", uuid);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadBool(message));
        }

        /// <summary>The switch for all of them, at the top of GNOME's Extensions app.</summary>
        public static async Task<bool> AreExtensionsOnAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = PropertyMessage(connection, "UserExtensionsEnabled");
            VariantValue isOn = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadVariant(message));
            return DBusReplies.Unwrap(isOn).GetBool();
        }

        /// <summary>GNOME's version: 50.1, or 51.beta.</summary>
        public static async Task<string> GetVersionAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = PropertyMessage(connection, "ShellVersion");
            VariantValue version = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadVariant(message));
            return DBusReplies.Unwrap(version).GetString();
        }

        /// <summary>Says the uuid of each extension that changes, until it is disposed.</summary>
        public static async Task<IDisposable> WatchExtensionsAsync(DBusConnection connection, Action<string> onChanged)
        {
            return await connection.WatchSignalAsync(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_EXTENSIONS, "ExtensionStateChanged",
                (Message message, object? state) => ReadText(message),
                (Notification<string> notification) =>
                {
                    if (notification.HasValue)
                        onChanged(notification.Value);
                },
                ObserverFlags.None,
                emitOnCapturedContext: false);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The calls' messages: the header names the interface and the method, then the arguments
        // follow in the order of the method's signature.
        private static MessageBuffer CallMessage(DBusConnection connection, string path, string @interface, string method, string argument)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, path, @interface, method, "s");
            writer.WriteString(argument);
            return writer.CreateMessage();
        }

        private static MessageBuffer GetLayoutMessage(DBusConnection connection)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_KEYBOARD_PATH, DBUS_KEYBOARD, "GetLayout");
            return writer.CreateMessage();
        }

        private static MessageBuffer SetLayoutMessage(DBusConnection connection, uint layout)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_KEYBOARD_PATH, DBUS_KEYBOARD, "SetLayout", "u");
            writer.WriteUInt32(layout);
            return writer.CreateMessage();
        }

        private static MessageBuffer PropertyMessage(DBusConnection connection, string property)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_PROPERTIES, "Get", "ss");
            writer.WriteString(DBUS_EXTENSIONS);
            writer.WriteString(property);
            return writer.CreateMessage();
        }

        // A signal's first argument too.
        private static string ReadText(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadString();
        }

        private static bool ReadBool(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadBool();
        }

        private static uint ReadUInt32(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadUInt32();
        }

        private static VariantValue ReadVariant(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadVariantValue();
        }

        // What its metadata.json says and where it stands, every number a double. Nothing at all for
        // one GNOME Shell does not know.
        private static GnomeExtensionInfo? ReadExtension(Message message)
        {
            Reader reader = message.GetBodyReader();
            Dictionary<string, VariantValue> extension = reader.ReadDictionaryOfStringToVariantValue();
            if (extension.Count == 0)
                return null;

            int state = (int)DBusReplies.Unwrap(extension["state"]).GetDouble();

            string error = string.Empty;
            if (state == FAILED)
                error = DBusReplies.ReadText(extension, "error");

            return new GnomeExtensionInfo
            {
                IsEnabled = DBusReplies.Unwrap(extension["enabled"]).GetBool(),
                IsActive = state == ACTIVE,
                IsOutOfDate = state == OUT_OF_DATE,
                Error = error,
            };
        }
    }
}
