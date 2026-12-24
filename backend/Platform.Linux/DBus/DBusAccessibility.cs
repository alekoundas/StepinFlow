using Platform.Linux.Enums;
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
        private const string DBUS_NULL_PATH = "/org/a11y/atspi/null";            // Where one that is not there is
        private const string DBUS_APPLICATION = "org.a11y.atspi.Application";    // The program, on its own node
        private const string DBUS_ACCESSIBLE = "org.a11y.atspi.Accessible";
        private const string DBUS_COMPONENT = "org.a11y.atspi.Component";        // Where it is
        private const string DBUS_TEXT = "org.a11y.atspi.Text";
        private const string DBUS_SELECTION = "org.a11y.atspi.Selection";        // A list's choosing among its children
        private const string DBUS_ACTION = "org.a11y.atspi.Action";              // Pressing it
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
            VariantValue isOn = await DBusProperties.GetAsync(session, DBUS_BUS_SERVICE, DBUS_BUS_PATH, DBUS_STATUS, "IsEnabled");
            return isOn.GetBool();
        }

        /// <summary>Turns the switch on or off for the whole desktop, and for good: the desktop keeps it in its settings.</summary>
        public static async Task TurnAsync(DBusConnection session, bool isOn)
        {
            await DBusProperties.SetAsync(session, DBUS_BUS_SERVICE, DBUS_BUS_PATH, DBUS_STATUS, "IsEnabled", VariantValue.Bool(isOn));
        }

        /// <summary>Calls onChanged with where the switch is each time anyone turns it, on the connection's thread.</summary>
        public static async Task<IDisposable> WatchSwitchAsync(DBusConnection session, Action<bool> onChanged)
        {
            return await DBusProperties.WatchAsync(session, DBUS_BUS_SERVICE, DBUS_BUS_PATH, DBUS_STATUS, "IsEnabled",
                (VariantValue isOn) => onChanged(isOn.GetBool()));
        }

        /// <summary>The accessibility bus's address. Asking starts the bus where nothing had.</summary>
        public static async Task<string> AddressAsync(DBusConnection session)
        {
            MessageBuffer messageBuffer = DBusCalls.WithoutArguments(session, DBUS_BUS_SERVICE, DBUS_BUS_PATH, DBUS_BUS_SERVICE, "GetAddress");
            return await session.CallMethodAsync(messageBuffer, (Message message, object? state) => DBusReplies.ReadString(message));
        }

        /// <summary>Each program on the accessibility bus, as its own node, whose children are its windows.</summary>
        public static async Task<List<AccessibleNode>> ProgramsAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = DBusCalls.WithoutArguments(connection, DBUS_REGISTRY, DBUS_ROOT_PATH, DBUS_ACCESSIBLE, "GetChildren");
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadNodes(message));
        }

        /// <summary>The process of a program on the bus. A Flatpak's is the go-between that brings it the bus.</summary>
        public static async Task<int> ProcessIdAsync(DBusConnection connection, string busName)
        {
            MessageBuffer messageBuffer = ProcessIdMessage(connection, busName);
            uint processId = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => DBusReplies.ReadUInt32(message));
            return (int)processId;
        }

        /// <summary>What a program on the bus is made with.</summary>
        public static async Task<ToolkitEnum> ToolkitAsync(DBusConnection connection, string busName)
        {
            VariantValue toolkit = await DBusProperties.GetAsync(connection, busName, DBUS_ROOT_PATH, DBUS_APPLICATION, "ToolkitName");
            switch (toolkit.GetString())
            {
                case "Chromium":
                    return ToolkitEnum.CHROMIUM;
                case "Gecko":
                    return ToolkitEnum.GECKO;

                // GTK 3 has it in small letters.
                case "GTK":
                    return ToolkitEnum.GTK_4;
                default:
                    return ToolkitEnum.OTHER;
            }
        }

        /// <summary>Has a Chromium window describe what is in it, which it does once a program asks for a node's relations.</summary>
        public static async Task WakeAsync(DBusConnection connection, AccessibleNode window)
        {
            MessageBuffer messageBuffer = DBusCalls.WithoutArguments(connection, window.BusName, window.Path, DBUS_ACCESSIBLE, "GetRelationSet");
            await connection.CallMethodAsync(messageBuffer);
        }

        /// <summary>In the order they are drawn.</summary>
        public static async Task<List<AccessibleNode>> ChildrenAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = DBusCalls.WithoutArguments(connection, node.BusName, node.Path, DBUS_ACCESSIBLE, "GetChildren");
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadNodes(message));
        }

        /// <summary>What it sits in: the program for a window. Null for one that sits in nothing any more.</summary>
        public static async Task<AccessibleNode?> ParentAsync(DBusConnection connection, AccessibleNode node)
        {
            VariantValue parent = await DBusProperties.GetAsync(connection, node.BusName, node.Path, DBUS_ACCESSIBLE, "Parent");
            string path = parent.GetItem(1).GetObjectPathAsString();
            if (path == DBUS_NULL_PATH)
                return null;

            return new AccessibleNode { BusName = parent.GetItem(0).GetString(), Path = path };
        }

        /// <summary>What is in it at a point of its window: the deepest there, or the next one down, as its program has it. Null when nothing is.</summary>
        public static async Task<AccessibleNode?> PartAtAsync(DBusConnection connection, AccessibleNode node, Point point)
        {
            MessageBuffer messageBuffer = PartAtMessage(connection, node, point);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadNode(message));
        }

        /// <summary>What it is, such as a window, a tab or a page: one of AT-SPI's role numbers.</summary>
        public static async Task<uint> RoleAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = DBusCalls.WithoutArguments(connection, node.BusName, node.Path, DBUS_ACCESSIBLE, "GetRole");
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => DBusReplies.ReadUInt32(message));
        }

        /// <summary>A window's is its title.</summary>
        public static async Task<string> NameAsync(DBusConnection connection, AccessibleNode node)
        {
            VariantValue name = await DBusProperties.GetAsync(connection, node.BusName, node.Path, DBUS_ACCESSIBLE, "Name");
            return name.GetString();
        }

        /// <summary>The states it is in, by AT-SPI's numbers.</summary>
        public static async Task<HashSet<int>> StatesAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = DBusCalls.WithoutArguments(connection, node.BusName, node.Path, DBUS_ACCESSIBLE, "GetState");
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadStates(message));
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
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => DBusReplies.ReadString(message));
        }

        /// <summary>
        /// Has a list choose its child at index, counted among all its children. False when it refuses,
        /// and throws for a list that cannot choose.
        /// </summary>
        public static async Task<bool> SelectChildAsync(DBusConnection connection, AccessibleNode list, int index)
        {
            MessageBuffer messageBuffer = IndexMessage(connection, list, DBUS_SELECTION, "SelectChild", index);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => DBusReplies.ReadBool(message));
        }

        /// <summary>Does its first action, which is what pressing it does. False when it refuses.</summary>
        public static async Task<bool> PressAsync(DBusConnection connection, AccessibleNode node)
        {
            MessageBuffer messageBuffer = IndexMessage(connection, node, DBUS_ACTION, "DoAction", 0);
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => DBusReplies.ReadBool(message));
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The calls' messages: the header names the interface and the method, then the arguments
        // follow in the order of the method's signature.
        private static MessageBuffer ProcessIdMessage(DBusConnection connection, string busName)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_SERVICE, "GetConnectionUnixProcessID", "s");
            writer.WriteString(busName);
            return writer.CreateMessage();
        }

        private static MessageBuffer PartAtMessage(DBusConnection connection, AccessibleNode node, Point point)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(node.BusName, node.Path, DBUS_COMPONENT, "GetAccessibleAtPoint", "iiu");
            writer.WriteInt32(point.X);
            writer.WriteInt32(point.Y);
            writer.WriteUInt32(WINDOW_COORDINATES);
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

        // (so): its program and path.
        private static AccessibleNode? ReadNode(Message message)
        {
            Reader reader = message.GetBodyReader();
            reader.AlignStruct();
            string busName = reader.ReadString();
            string path = reader.ReadObjectPathAsString();
            if (path == DBUS_NULL_PATH)
                return null;

            return new AccessibleNode { BusName = busName, Path = path };
        }

        // au: a bit for each state, 32 to a word.
        private static HashSet<int> ReadStates(Message message)
        {
            HashSet<int> states = new HashSet<int>();

            Reader reader = message.GetBodyReader();
            ArrayEnd end = reader.ReadArrayStart(DBusType.UInt32);
            for (int first = 0; reader.HasNext(end); first += 32)
            {
                uint word = reader.ReadUInt32();
                for (int bit = 0; bit < 32; bit++)
                {
                    if ((word & (1u << bit)) != 0)
                        states.Add(first + bit);
                }
            }

            return states;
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
    }
}
