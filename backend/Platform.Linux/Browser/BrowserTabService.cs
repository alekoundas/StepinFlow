using Core.Models.Business;
using Core.Ports;
using Platform.Linux.DBus;
using Platform.Linux.Enums;
using Platform.Linux.Models;
using Platform.Linux.Windowing;
using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Browser
{
    /// <summary>
    /// A browser window's address bar, tab strip and page, from AT-SPI, the desktop's accessibility,
    /// which is what UI Automation is on Windows. Chromium's browsers and Firefox show their tabs as
    /// page tabs, their address bar as the first field with text outside the page, and each tab's
    /// page as a document. A page is never walked into: what is in it is the site's, and walking it
    /// would take as long as the page is big.
    ///
    /// Programs describe themselves only while the desktop's switch for accessibility is on, and look
    /// at it as they start. The switch is browser tabs' permission, which launch turns on, so a browser
    /// open from before shows nothing until it is started again. Each read walks the browser's own
    /// controls again, a few hundred at most.
    /// </summary>
    internal sealed class BrowserTabService : IBrowserTabService
    {
        // AT-SPI's numbers for them.
        private const uint ROLE_COMBO_BOX = 11;
        private const uint ROLE_PAGE_TAB = 37;
        private const uint ROLE_ENTRY = 79;
        private const uint ROLE_DOCUMENT_FRAME = 82;
        private const uint ROLE_DOCUMENT_WEB = 95;
        private const int STATE_SELECTED = 23;
        private const int STATE_SHOWING = 25;

        // Past this it is not a browser's own controls.
        private const int MAXIMUM_ELEMENTS = 3000;

        private readonly WindowService _windows;
        private readonly AccessibilityBus _accessibility;

        public BrowserTabService(WindowService windows, AccessibilityBus accessibility)
        {
            _windows = windows;
            _accessibility = accessibility;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public BrowserWindow Read(WindowHandle window)
        {
            BrowserParts? parts = Walk(window);
            if (parts == null)
                return new BrowserWindow();

            return new BrowserWindow
            {
                Address = parts.Address,
                Page = PageOf(window, parts),
                TabCount = parts.Tabs.Count,
                FrontTab = Answer(FrontTabAsync(parts), -1),
            };
        }

        public bool SelectTab(WindowHandle window, int index)
        {
            BrowserParts? parts = Walk(window);
            if (parts == null || index < 0 || index >= parts.Tabs.Count)
                return false;

            return Answer(SelectAsync(parts.Connection, parts.Tabs[index]), false);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Null when the window is not open, its browser is not on the accessibility bus, or the
        // browser does not answer.
        private BrowserParts? Walk(WindowHandle window)
        {
            DesktopWindow? found = _windows.WindowOf(window);
            if (found == null)
                return null;

            return Answer(WalkAsync(found), null);
        }

        // In the order they are drawn, so a tab's place in the strip is its place in the list: a tab
        // in a group sits deeper than one outside it, and still between its neighbours.
        private async Task<BrowserParts?> WalkAsync(DesktopWindow window)
        {
            DBusConnection connection = await _accessibility.ConnectAsync();

            List<AccessibleWindow> windows = await _accessibility.WindowsAsync(window);
            if (windows.Count == 0)
                return null;

            BrowserParts parts = new BrowserParts(connection, window, windows[0]);
            AccessibleNode frame = windows[0].Node;

            Stack<PlacedNode> waiting = new Stack<PlacedNode>();
            PushInOrder(waiting, frame, await DBusAccessibility.ChildrenAsync(connection, frame));

            for (int seen = 0; waiting.Count > 0 && seen < MAXIMUM_ELEMENTS; seen++)
            {
                PlacedNode placed = waiting.Pop();
                uint role = await DBusAccessibility.RoleAsync(connection, placed.Node);

                // The page in front is the one showing; one switched away from is not.
                if (role == ROLE_DOCUMENT_WEB || role == ROLE_DOCUMENT_FRAME)
                {
                    Rectangle bounds = await DBusAccessibility.ExtentsAsync(connection, placed.Node);
                    HashSet<int> states = await DBusAccessibility.StatesAsync(connection, placed.Node);
                    if (states.Contains(STATE_SHOWING))
                        parts.VisiblePage = Larger(parts.VisiblePage, bounds);

                    parts.Page = Larger(parts.Page, bounds);
                    continue;
                }

                if (role == ROLE_PAGE_TAB)
                    parts.Tabs.Add(placed);

                bool isField = role == ROLE_ENTRY || role == ROLE_COMBO_BOX;
                if (isField && parts.Address == null)
                    parts.Address = await TextOfAsync(connection, placed.Node);

                PushInOrder(waiting, placed.Node, await DBusAccessibility.ChildrenAsync(connection, placed.Node));
            }

            return parts;
        }

        // Last first, so the first is taken next.
        private static void PushInOrder(Stack<PlacedNode> waiting, AccessibleNode parent, List<AccessibleNode> children)
        {
            for (int i = children.Count - 1; i >= 0; i--)
                waiting.Push(new PlacedNode(children[i], parent, i));
        }

        // Null for a field that is empty, or has no text of its own, such as a combo box that only lists.
        private static async Task<string?> TextOfAsync(DBusConnection connection, AccessibleNode field)
        {
            try
            {
                string text = await DBusAccessibility.TextAsync(connection, field);
                if (text.Length > 0)
                    return text;
            }
            catch (DBusErrorReplyException)
            {
            }

            return null;
        }

        private Rectangle PageOf(WindowHandle window, BrowserParts parts)
        {
            // The page in front is the one showing. Each of a window's pages fills the same space, so
            // where none says it is, the largest is the front one's.
            Rectangle page = parts.VisiblePage;
            if (AreaOf(page) == 0)
                page = parts.Page;

            if (AreaOf(page) == 0 || AreaOf(parts.Window.Bounds) == 0)
                return Rectangle.Empty;

            // Empty when minimised, as there is nothing of it to see.
            Rectangle inside = _windows.GetWindowBounds(window, ignoreWindowBorders: true);
            if (inside.IsEmpty)
                return Rectangle.Empty;

            if (parts.Window.Toolkit == ToolkitEnum.CHROMIUM)
                return ChromiumPageOf(page, parts, inside);

            // Placed from the window's corner in the browser's own pixels, the desktop's or the
            // screen's: the window's width in both says which.
            double scale = (double)inside.Width / parts.Window.Bounds.Width;
            return new Rectangle(
                inside.X + (int)Math.Round((page.X - parts.Window.Bounds.X) * scale),
                inside.Y + (int)Math.Round((page.Y - parts.Window.Bounds.Y) * scale),
                (int)Math.Round(page.Width * scale),
                (int)Math.Round(page.Height * scale));
        }

        // Its page is in the screen's pixels, and its window in the desktop's.
        private static Rectangle ChromiumPageOf(Rectangle page, BrowserParts parts, Rectangle inside)
        {
            if (parts.Window.Corner is not PointF corner)
                return Rectangle.Empty;

            double scale = (double)inside.Width / parts.Found.Inside.Width;
            return new Rectangle(
                inside.X + page.X - (int)Math.Round(corner.X * scale),
                inside.Y + page.Y - (int)Math.Round(corner.Y * scale),
                page.Width,
                page.Height);
        }

        private static async Task<int> FrontTabAsync(BrowserParts parts)
        {
            for (int i = 0; i < parts.Tabs.Count; i++)
            {
                HashSet<int> states = await DBusAccessibility.StatesAsync(parts.Connection, parts.Tabs[i].Node);
                if (states.Contains(STATE_SELECTED))
                    return i;
            }

            return -1;
        }

        // A tab strip chooses a tab, and one that cannot still has its tabs pressed, which brings
        // them to the front.
        private static async Task<bool> SelectAsync(DBusConnection connection, PlacedNode tab)
        {
            try
            {
                if (await DBusAccessibility.SelectChildAsync(connection, tab.Parent, tab.Index))
                    return true;
            }
            catch (DBusErrorReplyException)
            {
            }

            return await DBusAccessibility.PressAsync(connection, tab.Node);
        }

        // What the browser says, or otherwise when it closed as it was asked or does not answer in time.
        private static T Answer<T>(Task<T> asking, T otherwise)
        {
            try
            {
                return DBusCalls.WaitFor(asking);
            }
            catch (Exception)
            {
                return otherwise;
            }
        }

        private static Rectangle Larger(Rectangle current, Rectangle candidate)
        {
            if (AreaOf(candidate) > AreaOf(current))
                return candidate;

            return current;
        }

        private static long AreaOf(Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return 0;

            return (long)bounds.Width * bounds.Height;
        }


        // ================================================================
        // Private types
        // ================================================================

        // What a walk found of the window, which the desktop and the browser each have, and the bus it was read over.
        private sealed record BrowserParts(DBusConnection Connection, DesktopWindow Found, AccessibleWindow Window)
        {
            public string? Address { get; set; }
            public Rectangle VisiblePage { get; set; } = Rectangle.Empty;
            public Rectangle Page { get; set; } = Rectangle.Empty;
            public List<PlacedNode> Tabs { get; } = new List<PlacedNode>();
        }

        // A node, and where among its parent's children it is.
        private sealed record PlacedNode(AccessibleNode Node, AccessibleNode Parent, int Index);
    }
}
