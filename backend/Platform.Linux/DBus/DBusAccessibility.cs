using Platform.Linux.Models;
using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// AT-SPI, the desktop's accessibility, where programs describe their windows and controls to
    /// screen readers and the like, as UI Automation has them on Windows. They do so on a bus of its
    /// own, whose address the session bus gives, and only while the desktop's switch for it is on.
    /// </summary>
    internal static class DBusAccessibility
    {
        private const string DBUS_BUS_SERVICE = "org.a11y.Bus";                  // On the session bus: the switch, and the accessibility bus's address
        private const string DBUS_BUS_PATH = "/org/a11y/bus";
        private const string DBUS_STATUS = "org.a11y.Status";                    // The switch, IsEnabled
        private const string DBUS_REGISTRY = "org.a11y.atspi.Registry";          // On the accessibility bus: the list of its programs
        private const string DBUS_ROOT_PATH = "/org/a11y/atspi/accessible/root"; // The registry's own node, and each program's
        private const string DBUS_NULL_PATH = "/org/a11y/atspi/null";            // Where a child that is gone is
        private const string DBUS_ACCESSIBLE = "org.a11y.atspi.Accessible";
        private const string DBUS_COMPONENT = "org.a11y.atspi.Component";        // Where it is
        private const string DBUS_TEXT = "org.a11y.atspi.Text";
        private const string DBUS_SELECTION = "org.a11y.atspi.Selection";        // A list's choosing among its children
        private const string DBUS_ACTION = "org.a11y.atspi.Action";              // Pressing it
        private const string DBUS_PROPERTIES = "org.freedesktop.DBus.Properties";
        private const string DBUS_SERVICE = "org.freedesktop.DBus";              // The bus itself, which knows each program's process
        private const string DBUS_OBJECT_PATH = "/org/freedesktop/DBus";

        // From the window's corner. Wayland tells no program where its window is, so its screen
        // coordinates are not real.
        private const uint WINDOW_COORDINATES = 1;


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Whether the desktop's switch for accessibility is on.</summary>
        public static async Task<bool> IsOnAsync(DBusConnection session)
        {
            MessageBuffer messageBuffer = PropertyMessage(session, DBUS_BUS_SERVICE, DBUS_BUS_PATH, DBUS_STATUS, "IsEnabled");
            VariantValue value = await session.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadVariant(message));
            return DBusReplies.Unwrap(value).GetBool();
        }

        /// <summary>Turns the switch on or off for the whole desktop, and for good: the desktop keeps it in its settings.</summary>
        public static async Task TurnAsync(DBusConnection session, bool isOn)
        {
            MessageBuffer messageBuffer = TurnMessage(session, isOn);
            await session.CallMethodAsync(messageBuffer);
        }

        /// <summary>Calls onChanged with where the switch is each time anyone turns it, on the connection's thread.</summary>
        public static async Task<IDisposable> WatchSwitchAsync(DBusConnection session, Action<bool> onChanged)
        {
            return await session.WatchSignalAsync(DBUS_BUS_SERVICE, DBUS_BUS_PATH, DBUS_PROPERTIES, "PropertiesChanged",
                (Message message, object? state) => ReadSwitchChange(message),
                (Notification<bool?> notification) =>
                {
                    if (notification.HasValue && notification.Value is bool isOn)
                        onChanged(isOn);
                },
                ObserverFlags.None,
                emitOnCapturedContext: false);
        }

        /// <summary>The accessibility bus's address. Asking starts the bus where nothing had.</summary>
        public static async Task<string> AddressAsync(DBusConnection session)
        {
            MessageBuffer messageBuffer = CallMessage(session, DBUS_BUS_SERVICE, DBUS_BUS_PATH, DBUS_BUS_SERVICE, "GetAddress");
            return await session.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadString(message));
        }

        /// <summary>Each program on the accessibility bus, as its own node, whose children are its windows.</summary>
        public static async Task<List<AccessibleNode>> ProgramsAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = CallMessage(connection, DBUS_REGISTRY, DBUS_ROOT_PATH, DBUS_ACCESSIBLE, "GetChildren");
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadNodes(message));
        }

        /// <summary>The process of a program on the bus. A Flatpak's is the go-between that brings it the bus.</summary>
        public static async Task<int> ProcessIdAsync(DBusConnection connection, string busName)
        {
            MessageBuffer messageBuffer = ProcessIdMessage(connection, busName);
            uint processId = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadUInt32(message));
            return (int)processId;
        }

        /// <summary>In the order they are drawn.</summary>
        public static async Task<List<AccessibleNode>> ChildrenAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = CallMessage(connection, node.BusName, node.Path, DBUS_ACCESSIBLE, "GetChildren");
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadNodes(message));
        }

        /// <summary>What it is, such as a window, a tab or a page: one of AT-SPI's role numbers.</summary>
        public static async Task<uint> RoleAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = CallMessage(connection, node.BusName, node.Path, DBUS_ACCESSIBLE, "GetRole");
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadUInt32(message));
        }

        /// <summary>A window's is its title.</summary>
        public static async Task<string> NameAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = PropertyMessage(connection, node.BusName, node.Path, DBUS_ACCESSIBLE, "Name");
            VariantValue value = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadVariant(message));
            return DBusReplies.Unwrap(value).GetString();
        }

        /// <summary>A bit for each state it is in, numbered as AT-SPI numbers them, 32 to a word.</summary>
        public static async Task<List<uint>> StatesAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = CallMessage(connection, node.BusName, node.Path, DBUS_ACCESSIBLE, "GetState");
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadWords(message));
        }

        /// <summary>Where it is in its window, in its program's own pixels.</summary>
        public static async Task<Rectangle> ExtentsAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = ExtentsMessage(connection, node);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadRectangle(message));
        }

        /// <summary>All of a field's text. Throws for a field with none of its own.</summary>
        public static async Task<string> TextAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = TextMessage(connection, node);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadString(message));
        }

        /// <summary>
        /// Has a list choose its child at index, counted among all its children. False when it refuses,
        /// and throws for a list that cannot choose.
        /// </summary>
        public static async Task<bool> SelectChildAsync(DBusConnection connection, AccessibleNode list, int index)
        {
            MessageBuffer messageBuffer = IndexMessage(connection, list, DBUS_SELECTION, "SelectChild", index);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadBool(message));
        }

        /// <summary>Does its first action, which is what pressing it does. False when it refuses.</summary>
        public static async Task<bool> PressAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = IndexMessage(connection, node, DBUS_ACTION, "DoAction", 0);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadBool(message));
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The calls' messages: the header names the interface and the method, then the arguments
        // follow in the order of the method's signature.
        private static MessageBuffer CallMessage(DBusConnection connection, string service, string path, string @interface, string method)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(service, path, @interface, method);
            return writer.CreateMessage();
        }

        private static MessageBuffer PropertyMessage(DBusConnection connection, string service, string path, string @interface, string property)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(service, path, DBUS_PROPERTIES, "Get", "ss");
            writer.WriteString(@interface);
            writer.WriteString(property);
            return writer.CreateMessage();
        }

        private static MessageBuffer TurnMessage(DBusConnection connection, bool isOn)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_BUS_SERVICE, DBUS_BUS_PATH, DBUS_PROPERTIES, "Set", "ssv");
            writer.WriteString(DBUS_STATUS);
            writer.WriteString("IsEnabled");
            writer.WriteVariantBool(isOn);
            return writer.CreateMessage();
        }

        private static MessageBuffer ProcessIdMessage(DBusConnection connection, string busName)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_SERVICE, "GetConnectionUnixProcessID", "s");
            writer.WriteString(busName);
            return writer.CreateMessage();
        }

        private static MessageBuffer ExtentsMessage(DBusConnection connection, AccessibleNode node)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(node.BusName, node.Path, DBUS_COMPONENT, "GetExtents", "u");
            writer.WriteUInt32(WINDOW_COORDINATES);
            return writer.CreateMessage();
        }

        // From the first character to the last, which -1 stands for.
        private static MessageBuffer TextMessage(DBusConnection connection, AccessibleNode node)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(node.BusName, node.Path, DBUS_TEXT, "GetText", "ii");
            writer.WriteInt32(0);
            writer.WriteInt32(-1);
            return writer.CreateMessage();
        }

        private static MessageBuffer IndexMessage(DBusConnection connection, AccessibleNode node, string @interface, string method, int index)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(node.BusName, node.Path, @interface, method, "i");
            writer.WriteInt32(index);
            return writer.CreateMessage();
        }

        // a(so): each one's program and path.
        private static List<AccessibleNode> ReadNodes(Message message)
        {
            List<AccessibleNode> nodes = new List<AccessibleNode>();

            Reader reader = message.GetBodyReader();
            ArrayEnd end = reader.ReadArrayStart(DBusType.Struct);
            while (reader.HasNext(end))
            {
                reader.AlignStruct();
                string busName = reader.ReadString();
                string path = reader.ReadObjectPathAsString();

                if (path != DBUS_NULL_PATH)
                    nodes.Add(new AccessibleNode { BusName = busName, Path = path });
            }

            return nodes;
        }

        private static List<uint> ReadWords(Message message)
        {
            List<uint> words = new List<uint>();

            Reader reader = message.GetBodyReader();
            ArrayEnd end = reader.ReadArrayStart(DBusType.UInt32);
            while (reader.HasNext(end))
                words.Add(reader.ReadUInt32());

            return words;
        }

        // (iiii): its corner, then its size.
        private static Rectangle ReadRectangle(Message message)
        {
            Reader reader = message.GetBodyReader();
            reader.AlignStruct();
            int x = reader.ReadInt32();
            int y = reader.ReadInt32();
            int width = reader.ReadInt32();
            int height = reader.ReadInt32();
            return new Rectangle(x, y, width, height);
        }

        private static string ReadString(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadString();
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

        // Properties.Get's reply: the value, in a variant.
        private static VariantValue ReadVariant(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadVariantValue();
        }

        // PropertiesChanged's (sa{sv}as): the interface, what changed to what, and what changed without
        // saying to what. Null when the switch is not among them.
        private static bool? ReadSwitchChange(Message message)
        {
            Reader reader = message.GetBodyReader();
            if (reader.ReadString() != DBUS_STATUS)
                return null;

            Dictionary<string, VariantValue> changed = reader.ReadDictionaryOfStringToVariantValue();
            if (!changed.TryGetValue("IsEnabled", out VariantValue value))
                return null;

            return DBusReplies.Unwrap(value).GetBool();
        }
    }
}
