using Platform.Linux.Enums;
using Platform.Linux.Models;
using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// The desktop's accessibility bus, and the desktop's windows found on it. Programs look at the
    /// desktop's switch for accessibility as they start, so one started while it was off is not on the
    /// bus. The switch is browser tabs' permission, so nothing here turns it.
    /// </summary>
    internal sealed class AccessibilityBus : IDisposable
    {
        // Null in a session without a bus.
        private readonly DBusConnection? _session;

        private readonly SemaphoreSlim _connecting = new SemaphoreSlim(1, 1);
        private DBusConnection? _accessibility;

        public AccessibilityBus() : this(DBusAddress.Session)
        {
        }

        /// <summary>For a test, which brings a bus of its own with the desktop's accessibility on it.</summary>
        public AccessibilityBus(string? sessionBus)
        {
            if (!string.IsNullOrEmpty(sessionBus))
                _session = new DBusConnection(new DBusConnectionOptions(sessionBus) { AutoConnect = true });
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Connects at the first call. Throws in a session without a bus.</summary>
        public async Task<DBusConnection> ConnectAsync()
        {
            if (_session == null)
                throw new InvalidOperationException("This session has no D-Bus session bus.");

            await _connecting.WaitAsync();
            try
            {
                if (_accessibility != null)
                    return _accessibility;

                string address = await DBusAccessibility.AddressAsync(_session);
                _accessibility = new DBusConnection(new DBusConnectionOptions(address) { AutoConnect = true });
                return _accessibility;
            }
            finally
            {
                _connecting.Release();
            }
        }

        /// <summary>The windows of its program titled as it is: more than one when two are titled alike.</summary>
        public async Task<List<AccessibleWindow>> WindowsAsync(DesktopWindow window)
        {
            DBusConnection connection = await ConnectAsync();

            // A Flatpak's program reaches the bus through a go-between of another process, so where none
            // has the window's process, every program's windows are looked at.
            List<AccessibleNode> programs = await DBusAccessibility.ProgramsAsync(connection);
            List<AccessibleNode> own = await ProgramsOfAsync(connection, programs, window.ProcessId);
            bool isOwn = own.Count > 0;
            if (isOwn)
                programs = own;

            List<AccessibleNode> titled = new List<AccessibleNode>();
            List<AccessibleNode> nearly = new List<AccessibleNode>();
            foreach (AccessibleNode program in programs)
            {
                List<AccessibleNode> nodes = await DBusAccessibility.ChildrenAsync(connection, program);
                foreach (AccessibleNode node in nodes)
                {
                    string name = await DBusAccessibility.NameAsync(connection, node);
                    if (name == window.Title)
                        titled.Add(node);
                    else if (isOwn && IsNearly(name, window.Title))
                        nearly.Add(node);
                }
            }

            if (titled.Count == 0)
                titled = nearly;

            List<AccessibleWindow> windows = new List<AccessibleWindow>();
            foreach (AccessibleNode node in titled)
                windows.Add(await DescribeAsync(connection, node, window));

            return windows;
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static async Task<List<AccessibleNode>> ProgramsOfAsync(DBusConnection connection, List<AccessibleNode> programs, int processId)
        {
            List<AccessibleNode> own = new List<AccessibleNode>();
            foreach (AccessibleNode program in programs)
            {
                if (await DBusAccessibility.ProcessIdAsync(connection, program.BusName) == processId)
                    own.Add(program);
            }

            return own;
        }

        // Chrome adds the profile or Incognito to the name, and Qt the program to the title.
        private static bool IsNearly(string name, string title)
        {
            if (name.Length == 0 || title.Length == 0)
                return false;

            return name.StartsWith(title, StringComparison.Ordinal) || title.StartsWith(name, StringComparison.Ordinal);
        }

        private static async Task<AccessibleWindow> DescribeAsync(DBusConnection connection, AccessibleNode node, DesktopWindow window)
        {
            ToolkitEnum toolkit = await DBusAccessibility.ToolkitAsync(connection, node.BusName);
            if (toolkit == ToolkitEnum.CHROMIUM)
                await DBusAccessibility.WakeAsync(connection, node);

            Rectangle bounds = await DBusAccessibility.ExtentsAsync(connection, node);
            return new AccessibleWindow { Node = node, Toolkit = toolkit, Bounds = bounds, Corner = CornerOf(bounds, window) };
        }

        // Some programs have the window alone, and some all they paint, with the shadow around it.
        private static PointF? CornerOf(Rectangle bounds, DesktopWindow window)
        {
            if (IsSameSize(bounds, window.Inside))
                return bounds.Location;

            if (IsSameSize(bounds, window.Surface))
                return new PointF(bounds.X + window.Inside.X - window.Surface.X, bounds.Y + window.Inside.Y - window.Surface.Y);

            return null;
        }

        // Short of what rounding takes off it, on a monitor at 125% say.
        private static bool IsSameSize(Rectangle bounds, RectangleF window)
        {
            return !window.IsEmpty && Math.Abs(bounds.Width - window.Width) < 2 && Math.Abs(bounds.Height - window.Height) < 2;
        }


        // ================================================================
        // Dispose
        // ================================================================

        public void Dispose()
        {
            _accessibility?.Dispose();
            _session?.Dispose();
            _connecting.Dispose();
        }
    }
}
