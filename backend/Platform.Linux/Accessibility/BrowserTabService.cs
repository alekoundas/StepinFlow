using Core.Models.Business;
using Core.Ports;
using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.Windowing;
using System.Collections.Concurrent;
using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Accessibility
{
    /// <summary>
    /// A browser window's address bar, tab strip and page, from AT-SPI, the desktop's accessibility,
    /// which is what UI Automation is on Windows. Chromium's browsers and Firefox show their tabs as
    /// page tabs, their address bar as the first field with text outside the page, and each tab's
    /// page as a document. A page is never walked into: what is in it is the site's, and walking it
    /// would take as long as the page is big.
    ///
    /// Programs describe themselves only while the desktop's switch for accessibility is on, and look
    /// at it as they start. The first read turns it on, for good, so a browser open from before shows
    /// nothing until it is started again. Each read walks the browser's own controls again, a few
    /// hundred at most.
    /// </summary>
    public sealed class BrowserTabService : IBrowserTabService, IDisposable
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

        // A browser answers each question within a millisecond or so, and a read asks a few hundred.
        private const int ANSWERS_WITHIN_MS = 5_000;

        private const string TURNED_ON = "[Browser tabs] Turned on the desktop's accessibility, which a browser looks at as it starts: one open from before shows its tabs once it is started again.";

        private readonly LinuxWindowService _windows;

        // Null in a session without a bus.
        private readonly DBusConnection? _session;

        // The accessibility bus, connected at the first read.
        private readonly SemaphoreSlim _connecting = new SemaphoreSlim(1, 1);
        private DBusConnection? _accessibility;

        public BrowserTabService(LinuxWindowService windows) : this(windows, DBusAddress.Session)
        {
        }

        /// <summary>For a test, which brings a bus of its own with the desktop's accessibility on it.</summary>
        public BrowserTabService(LinuxWindowService windows, string? sessionBus)
        {
            _windows = windows;
            if (!string.IsNullOrEmpty(sessionBus))
                _session = new DBusConnection(new DBusConnectionOptions(sessionBus) { AutoConnect = true });
        }


        // ================================================================
        // Public methods
        // ================================================================

        public string? FrontAddress(WindowHandle window)
        {
            return Read(window)?.Address;
        }

        public Rectangle PageBounds(WindowHandle window)
        {
            BrowserParts? parts = Read(window);
            if (parts == null)
                return Rectangle.Empty;

            // Empty when minimised, as there is nothing of it to see.
            Rectangle inside = _windows.GetWindowBounds(window, ignoreWindowBorders: true);
            if (inside.IsEmpty || parts.Frame.Width <= 0)
                return Rectangle.Empty;

            // The page in front is the one showing. Each of a window's pages fills the same space, so
            // where none says it is, the largest is the front one's.
            Rectangle page = parts.VisiblePage;
            if (AreaOf(page) == 0)
                page = parts.Page;

            if (AreaOf(page) == 0)
                return Rectangle.Empty;

            // Placed from the window's corner in the browser's own pixels, the desktop's or the
            // screen's: the window's width in both says which.
            double scale = (double)inside.Width / parts.Frame.Width;
            return new Rectangle(
                inside.X + (int)Math.Round((page.X - parts.Frame.X) * scale),
                inside.Y + (int)Math.Round((page.Y - parts.Frame.Y) * scale),
                (int)Math.Round(page.Width * scale),
                (int)Math.Round(page.Height * scale));
        }

        public int TabCount(WindowHandle window)
        {
            BrowserParts? parts = Read(window);
            if (parts == null)
                return 0;

            return parts.Tabs.Count;
        }

        public int FrontTab(WindowHandle window)
        {
            BrowserParts? parts = Read(window);
            if (parts == null)
                return -1;

            return Answer(FrontTabAsync(parts), -1);
        }

        public bool SelectTab(WindowHandle window, int index)
        {
            BrowserParts? parts = Read(window);
            if (parts == null || index < 0 || index >= parts.Tabs.Count)
                return false;

            return Answer(SelectAsync(parts.Connection, parts.Tabs[index]), false);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Null when the window is not open, its browser is not on the accessibility bus, or the
        // browser does not answer.
        private BrowserParts? Read(WindowHandle window)
        {
            LinuxWindow? found = _windows.WindowOf(window);
            if (found == null || _session == null)
                return null;

            return Answer(ReadAsync(_session, found), null);
        }

        // In the order they are drawn, so a tab's place in the strip is its place in the list: a tab
        // in a group sits deeper than one outside it, and still between its neighbours.
        private async Task<BrowserParts?> ReadAsync(DBusConnection session, LinuxWindow window)
        {
            DBusConnection connection = await AccessibilityAsync(session);

            AccessibleNode? frame = await FrameAsync(connection, window);
            if (frame == null)
                return null;

            BrowserParts parts = new BrowserParts(connection) { Frame = await DBusAccessibility.ExtentsAsync(connection, frame) };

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
                    if (HasState(await DBusAccessibility.StatesAsync(connection, placed.Node), STATE_SHOWING))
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

        // Connected at the first read, which turns the switch on first where it is off.
        private async Task<DBusConnection> AccessibilityAsync(DBusConnection session)
        {
            await _connecting.WaitAsync();
            try
            {
                if (_accessibility != null)
                    return _accessibility;

                if (!await DBusAccessibility.IsOnAsync(session))
                {
                    await DBusAccessibility.TurnOnAsync(session);
                    Console.Error.WriteLine(TURNED_ON);
                }

                string address = await DBusAccessibility.AddressAsync(session);
                _accessibility = new DBusConnection(new DBusConnectionOptions(address) { AutoConnect = true });
                return _accessibility;
            }
            finally
            {
                _connecting.Release();
            }
        }

        // A program has a node for each of its windows, named as the window is titled. A Flatpak's
        // program reaches the bus through a go-between of another process, so where no program has
        // the window's process, every program's windows are looked at.
        private static async Task<AccessibleNode?> FrameAsync(DBusConnection connection, LinuxWindow window)
        {
            List<AccessibleNode> programs = await DBusAccessibility.ProgramsAsync(connection);

            List<AccessibleNode> own = new List<AccessibleNode>();
            foreach (AccessibleNode program in programs)
            {
                if (await DBusAccessibility.ProcessIdAsync(connection, program.BusName) == window.ProcessId)
                    own.Add(program);
            }

            if (own.Count > 0)
                programs = own;

            foreach (AccessibleNode program in programs)
            {
                List<AccessibleNode> frames = await DBusAccessibility.ChildrenAsync(connection, program);
                foreach (AccessibleNode frame in frames)
                {
                    if (await DBusAccessibility.NameAsync(connection, frame) == window.Title)
                        return frame;
                }
            }

            return null;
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

        private static async Task<int> FrontTabAsync(BrowserParts parts)
        {
            for (int i = 0; i < parts.Tabs.Count; i++)
            {
                if (HasState(await DBusAccessibility.StatesAsync(parts.Connection, parts.Tabs[i].Node), STATE_SELECTED))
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
            // Its own, so an answer that comes too late reaches nobody.
            BlockingCollection<T> answers = new BlockingCollection<T>();
            _ = HearAsync(asking, otherwise, answers);

            if (answers.TryTake(out T? answer, ANSWERS_WITHIN_MS))
                return answer;

            return otherwise;
        }

        // Never throws.
        private static async Task HearAsync<T>(Task<T> asking, T otherwise, BlockingCollection<T> answers)
        {
            try
            {
                answers.Add(await asking);
            }
            catch (Exception)
            {
                answers.Add(otherwise);
            }
        }

        private static bool HasState(List<uint> words, int state)
        {
            int word = state / 32;
            return word < words.Count && (words[word] & (1u << (state % 32))) != 0;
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
        // Dispose
        // ================================================================

        public void Dispose()
        {
            _accessibility?.Dispose();
            _session?.Dispose();
            _connecting.Dispose();
        }


        // ================================================================
        // Private types
        // ================================================================

        // What a read found of the window, and the bus it was read over.
        private sealed record BrowserParts(DBusConnection Connection)
        {
            public string? Address { get; set; }
            public Rectangle Frame { get; set; } = Rectangle.Empty;
            public Rectangle VisiblePage { get; set; } = Rectangle.Empty;
            public Rectangle Page { get; set; } = Rectangle.Empty;
            public List<PlacedNode> Tabs { get; } = new List<PlacedNode>();
        }

        // A node, and where among its parent's children it is.
        private sealed record PlacedNode(AccessibleNode Node, AccessibleNode Parent, int Index);
    }
}
