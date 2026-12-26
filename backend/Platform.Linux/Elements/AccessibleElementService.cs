using Core.Models.Business;
using Core.Ports;
using Platform.Linux.DBus;
using Platform.Linux.Enums;
using Platform.Linux.Models;
using Platform.Linux.Windowing;
using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Elements
{
    /// <summary>
    /// The element at a point, from AT-SPI, the desktop's accessibility: what a screen reader would say
    /// about it. Browsers, Electron's programs, GTK 3's and Qt's answer with the element itself, and one
    /// that draws its own pixels, such as a game, is not on that bus.
    ///
    /// Wayland tells no program where its window is, so a program is asked in its window's coordinates:
    /// the window manager says which window is there, and its title finds it among its program's. A menu
    /// or a drop-down list is a window without a title, so nothing is said of one. GTK 4 has its parts
    /// further up and left than they are drawn, so nothing is said of its programs either.
    ///
    /// Asking has Chromium describe its pages if nothing had, so the first press of a recording can cost
    /// it a moment.
    /// </summary>
    internal sealed class AccessibleElementService : IAccessibleElementService
    {
        // AT-SPI's numbers for them.
        private const uint ROLE_PAGE_TAB_LIST = 38;
        private const uint ROLE_PANEL = 39;
        private const uint ROLE_PASSWORD_TEXT = 40;
        private const uint ROLE_TOGGLE_BUTTON = 62;
        private const uint ROLE_APPLICATION = 75;
        private const uint ROLE_DOCUMENT_FRAME = 82;
        private const uint ROLE_DOCUMENT_WEB = 95;
        private const uint ROLE_SWITCH = 130;
        private const int STATE_CHECKED = 4;
        private const int STATE_ENABLED = 8;
        private const int STATE_EXPANDABLE = 9;
        private const int STATE_PRESSED = 20;
        private const int STATE_SELECTED = 23;
        private const int STATE_SHOWING = 25;
        private const int STATE_READ_ONLY = 43;

        // Deep enough for a button in a card in a list in a page in a browser.
        private const int MAXIMUM_DEPTH = 24;
        private const int MAXIMUM_INSIDE = 4;

        // Past this it is not a browser's own controls.
        private const int MAXIMUM_PARTS = 500;

        // A page is asked again until it has its answer, and no longer than a click takes.
        private const int ASK_AGAIN_MS = 10;
        private const int MAXIMUM_QUESTIONS = 10;

        // AT-SPI's roles by their numbers, in the words Windows' adapter has for the same things.
        private static readonly string[] ROLES =
        [
            "", "", "dialog", "", "", "calendar", "image", "check box", "menu item", "dialog",
            "header item", "combo box", "text field", "", "", "", "dialog", "", "", "dialog",
            "pane", "", "dialog", "window", "", "", "image", "image", "pane", "text",
            "", "list", "list item", "menu", "menu bar", "menu item", "pane", "tab item", "tab", "group",
            "text field", "menu", "progress bar", "button", "radio button", "menu item", "", "header item", "scroll bar", "pane",
            "separator", "slider", "spinner", "pane", "status bar", "table", "data item", "header item", "header item", "",
            "document", "text field", "button", "tool bar", "tool tip", "tree", "data grid", "", "pane", "window",
            "", "group", "group", "text", "", "", "text field", "text field", "pane", "text field",
            "", "text", "document", "text", "document", "group", "", "group", "link", "",
            "data item", "tree item", "document", "document", "document", "document", "document", "group", "list", "group",
            "image", "group", "group", "progress bar", "title bar", "group", "", "", "", "group",
            "group", "", "", "", "", "", "text", "", "", "",
            "", "", "", "", "", "", "", "", "", "button",
            "button",
        ];

        // What is pressed as a whole, and what it is made of.
        private static readonly HashSet<string> CONTROLS = ["button", "link", "check box", "radio button", "menu item", "tab item", "combo box", "text field", "slider", "spinner"];
        private static readonly HashSet<string> CONTROL_PARTS = ["", "text", "image", "group", "pane"];

        // What a press is worth saying it sat in.
        private static readonly HashSet<string> CONTAINERS = ["dialog", "window", "document", "group", "list", "list item", "menu", "tool bar", "tab item", "data grid", "table", "tree", "pane"];

        private readonly WindowService _windows;
        private readonly AccessibilityBus _accessibility;

        public AccessibleElementService(WindowService windows, AccessibilityBus accessibility)
        {
            _windows = windows;
            _accessibility = accessibility;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public AccessibleElement? ElementAt(Point point)
        {
            DesktopWindow? window = _windows.WindowAt(point);
            if (window == null || window.Title.Length == 0)
                return null;

            // A title bar the window manager drew is no part of the program's.
            Rectangle inside = _windows.BoundsOf(window, ignoreWindowBorders: true);
            if (!inside.Contains(point))
                return null;

            try
            {
                return DBusCalls.WaitFor(ElementAsync(window, inside, point));
            }
            catch (DBusErrorReplyException)
            {
                // Gone as it was asked about, or a program that does not answer.
                return null;
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<AccessibleElement?> ElementAsync(DesktopWindow window, Rectangle inside, Point point)
        {
            List<AccessibleWindow> windows = await _accessibility.WindowsAsync(window);
            List<AccessibleWindow> placed = windows.Where(x => x.Corner != null && x.Toolkit != ToolkitEnum.GTK_4).ToList();

            // Two of one title and one size cannot be told apart.
            if (placed.Count != 1)
                return null;

            DBusConnection connection = await _accessibility.ConnectAsync();
            AccessibleWindow found = placed[0];
            PointF corner = found.Corner!.Value;

            // The screen's pixels to one of the desktop's, and where on the screen its program counts from.
            float scale = inside.Width / window.Inside.Width;
            PointF start = new PointF(inside.X - corner.X * scale, inside.Y - corner.Y * scale);

            if (found.Toolkit == ToolkitEnum.CHROMIUM || found.Toolkit == ToolkitEnum.GECKO)
                return await BrowserElementAsync(connection, found, point, start, scale);

            AccessibleNode? deepest = await DeepestAsync(connection, found.Node, FromScreen(point, start, scale));
            if (deepest == null)
                return null;

            return await DescribeAsync(connection, deepest, found.Toolkit, start, scale);
        }

        private static Point FromScreen(Point point, PointF start, float scale)
        {
            return new Point((int)((point.X - start.X) / scale), (int)((point.Y - start.Y) / scale));
        }

        private static Rectangle ToScreen(Rectangle bounds, PointF start, float scale)
        {
            return Rectangle.Round(new RectangleF(start.X + bounds.X * scale, start.Y + bounds.Y * scale, bounds.Width * scale, bounds.Height * scale));
        }

        // One level at a time, as GTK 3 answers.
        private static async Task<AccessibleNode?> DeepestAsync(DBusConnection connection, AccessibleNode window, Point point)
        {
            AccessibleNode? deepest = null;
            AccessibleNode? part = await NextPartAsync(connection, window, point);

            for (int depth = 0; part != null && part.Path != deepest?.Path && depth < MAXIMUM_DEPTH; depth++)
            {
                deepest = part;
                part = await NextPartAsync(connection, part, point);
            }

            return deepest;
        }

        // GTK 3 has a notebook's page inside its tab: the notebook finds nothing at a point on the page,
        // and the tab answers with the page wherever the point is. So a part is taken only where the
        // point is in it.
        private static async Task<AccessibleNode?> NextPartAsync(DBusConnection connection, AccessibleNode node, Point point)
        {
            AccessibleNode? part = await DBusAccessibility.PartAtAsync(connection, node, point);
            if (part == null && await DBusAccessibility.RoleAsync(connection, node) == ROLE_PAGE_TAB_LIST)
            {
                AccessibleNode? tab = await FrontTabAsync(connection, node);
                if (tab != null)
                    part = await DBusAccessibility.PartAtAsync(connection, tab, point);
            }

            if (part == null)
                return null;

            Rectangle bounds = await DBusAccessibility.ExtentsAsync(connection, part);
            if (!bounds.Contains(point))
                return null;

            return part;
        }

        private static async Task<AccessibleNode?> FrontTabAsync(DBusConnection connection, AccessibleNode notebook)
        {
            List<AccessibleNode> tabs = await DBusAccessibility.ChildrenAsync(connection, notebook);
            foreach (AccessibleNode tab in tabs)
            {
                HashSet<int> states = await DBusAccessibility.StatesAsync(connection, tab);
                if (states.Contains(STATE_SELECTED))
                    return tab;
            }

            return null;
        }

        // A browser answers with the deepest part at once, and takes the point in the screen's pixels. For
        // a page it answers with what it last knew and only then asks the page, so the first answer is
        // not taken. Chromium has what is in its page in the screen's pixels too, and everything else is
        // in the desktop's.
        private static async Task<AccessibleElement?> BrowserElementAsync(DBusConnection connection, AccessibleWindow window, Point point, PointF start, float scale)
        {
            Point logical = FromScreen(point, start, scale);
            Point physical = FromScreen(point, start, 1);
            AccessibleNode? page = null;
            bool isAnswered = false;

            for (int asked = 0; asked < MAXIMUM_QUESTIONS; asked++)
            {
                if (window.Toolkit == ToolkitEnum.CHROMIUM)
                    page ??= await PageAtAsync(connection, window.Node, logical);

                AccessibleNode? part = await DBusAccessibility.PartAtAsync(connection, page ?? window.Node, physical);
                if (part != null)
                {
                    AccessibleElement element = await DescribeAsync(connection, part, window.Toolkit, start, page == null ? scale : 1);

                    // Where a page is still on its way there is an empty panel, or a page without a name.
                    bool isAnswer = element.Name.Length > 0 || (element.Role != "pane" && element.Role != "document");
                    if (isAnswer && isAnswered)
                        return element;

                    isAnswered = isAnswer;
                }

                await Task.Delay(ASK_AGAIN_MS);
            }

            return null;
        }

        // Chromium's window answers with an empty panel that lies over its page, so the page is looked
        // for among the parts around the point. Its own place is not asked, as it is in the screen's
        // pixels and not the desktop's.
        private static async Task<AccessibleNode?> PageAtAsync(DBusConnection connection, AccessibleNode window, Point point)
        {
            Stack<AccessibleNode> waiting = new Stack<AccessibleNode>();
            waiting.Push(window);

            for (int seen = 0; waiting.Count > 0 && seen < MAXIMUM_PARTS; seen++)
            {
                AccessibleNode part = waiting.Pop();
                uint role = await DBusAccessibility.RoleAsync(connection, part);

                if (role == ROLE_DOCUMENT_WEB || role == ROLE_DOCUMENT_FRAME)
                {
                    // One switched away from is not showing.
                    HashSet<int> states = await DBusAccessibility.StatesAsync(connection, part);
                    if (states.Contains(STATE_SHOWING))
                        return part;

                    continue;
                }

                Rectangle bounds = await DBusAccessibility.ExtentsAsync(connection, part);
                if (!bounds.Contains(point))
                    continue;

                List<AccessibleNode> children = await DBusAccessibility.ChildrenAsync(connection, part);
                foreach (AccessibleNode child in children)
                    waiting.Push(child);
            }

            return null;
        }

        private static async Task<AccessibleElement> DescribeAsync(DBusConnection connection, AccessibleNode node, ToolkitEnum toolkit, PointF start, float scale)
        {
            List<Part> parts = await PartsAsync(connection, node);
            int pressed = IndexOfPressed(parts, toolkit);
            HashSet<int> states = await DBusAccessibility.StatesAsync(connection, parts[pressed].Node);
            Rectangle bounds = await DBusAccessibility.ExtentsAsync(connection, parts[pressed].Node);
            bool isFilled = await IsFilledAsync(connection, parts[pressed]);

            return new AccessibleElement
            {
                Role = parts[pressed].Word,
                Name = parts[pressed].Name,
                Bounds = ToScreen(bounds, start, scale),

                // Chromium has a field that is only read as one or the other.
                IsEnabled = states.Contains(STATE_ENABLED) || states.Contains(STATE_READ_ONLY),
                IsChecked = CheckedOf(parts[pressed], states, toolkit),
                IsPassword = parts[pressed].Role == ROLE_PASSWORD_TEXT,
                IsFilled = isFilled,
                Inside = ContainersOf(parts, pressed),
            };
        }

        // It and what it sits in, nearest first, up to its window.
        private static async Task<List<Part>> PartsAsync(DBusConnection connection, AccessibleNode node)
        {
            List<Part> parts = new List<Part>();

            AccessibleNode? next = node;
            while (next != null && parts.Count <= MAXIMUM_DEPTH)
            {
                uint role = await DBusAccessibility.RoleAsync(connection, next);
                if (role == ROLE_APPLICATION)
                    break;

                string name = await DBusAccessibility.NameAsync(connection, next);
                name = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                parts.Add(new Part(next, role, WordOf(role, name), name));

                next = await DBusAccessibility.ParentAsync(connection, next);
            }

            return parts;
        }

        // GTK's and Chromium's windows are full of panels that only hold others.
        private static string WordOf(uint role, string name)
        {
            if (role >= ROLES.Length)
                return string.Empty;

            if (role == ROLE_PANEL && name.Length == 0)
                return "pane";

            return ROLES[role];
        }

        // A button's words and picture can be parts of their own: a press on them is one on the button.
        // What is in a tab is that in a browser, and in GTK 3 the tab's page.
        private static int IndexOfPressed(List<Part> parts, ToolkitEnum toolkit)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                bool isPageInTab = i > 0 && parts[i].Word == "tab item" && toolkit == ToolkitEnum.OTHER;
                if (CONTROLS.Contains(parts[i].Word) && !isPageInTab)
                    return i;

                if (!CONTROL_PARTS.Contains(parts[i].Word))
                    break;
            }

            return 0;
        }

        // Qt has whatever the mouse holds down as pressed. In a page it is what a toggle is while on, and
        // what only opens and closes is a toggle too.
        private static bool? CheckedOf(Part part, HashSet<int> states, ToolkitEnum toolkit)
        {
            bool isToggle = (part.Role == ROLE_TOGGLE_BUTTON || part.Role == ROLE_SWITCH) && !states.Contains(STATE_EXPANDABLE);
            if (!isToggle && part.Word != "check box" && part.Word != "radio button")
                return null;

            if (isToggle && toolkit != ToolkitEnum.OTHER && states.Contains(STATE_PRESSED))
                return true;

            return states.Contains(STATE_CHECKED);
        }

        // One that does not say, such as a combo box that only lists, counts as filled.
        private static async Task<bool> IsFilledAsync(DBusConnection connection, Part part)
        {
            if (part.Word != "text field" && part.Word != "combo box")
                return false;

            try
            {
                string text = await DBusAccessibility.TextAsync(connection, part.Node);
                return !string.IsNullOrWhiteSpace(text);
            }
            catch (DBusErrorReplyException)
            {
                return true;
            }
        }

        // What it sits in that has a name, nearest first.
        private static List<AccessibleElement> ContainersOf(List<Part> parts, int pressed)
        {
            return parts
                .Skip(pressed + 1)
                .Where(x => x.Name.Length > 0 && CONTAINERS.Contains(x.Word))
                .Take(MAXIMUM_INSIDE)
                .Select(x => new AccessibleElement { Role = x.Word, Name = x.Name })
                .ToList();
        }


        // ================================================================
        // Private types
        // ================================================================

        // An element, with the word for its role.
        private sealed record Part(AccessibleNode Node, uint Role, string Word, string Name);
    }
}
