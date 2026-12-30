using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.Tests.DBus;
using System.Drawing;
using System.Globalization;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.Browser
{
    /// <summary>
    /// Stands where the desktop's accessibility stands, on a bus of the test's own: the switch, the
    /// list of programs, and a browser describing its windows as Firefox does, or as Chromium does. The
    /// bus is its own accessibility bus too. Each window's pages come before its toolbar, each with a
    /// field of its own, so a read that went into a page would find that field before the address bar.
    /// </summary>
    internal sealed class FakeAccessibility : IAsyncDisposable
    {
        private const string SWITCH_PATH = "/org/a11y/bus";
        private const string ROOT_PATH = "/org/a11y/atspi/accessible/root";
        private const string NODE_PATH = "/org/a11y/atspi/accessible/";
        private const string NULL_PATH = "/org/a11y/atspi/null";
        private const string UNKNOWN_OBJECT = "org.freedesktop.DBus.Error.UnknownObject";
        private const string SERVICE_UNKNOWN = "org.freedesktop.DBus.Error.ServiceUnknown";
        private const string ACCESS_DENIED = "org.freedesktop.DBus.Error.AccessDenied";

        // AT-SPI's numbers for them.
        private const uint ROLE_COMBO_BOX = 11;
        private const uint ROLE_FRAME = 23;
        private const uint ROLE_PAGE_TAB = 37;
        private const uint ROLE_PAGE_TAB_LIST = 38;
        private const uint ROLE_PUSH_BUTTON = 43;
        private const uint ROLE_TOOL_BAR = 63;
        private const uint ROLE_APPLICATION = 75;
        private const uint ROLE_ENTRY = 79;
        private const uint ROLE_DOCUMENT_WEB = 95;
        private const int STATE_SELECTED = 23;
        private const int STATE_SHOWING = 25;

        // Where a browser's page starts, below the shadow and its toolbar.
        private const int PAGE_Y = 108;

        private readonly TestBus _bus;
        private readonly DBusConnection _desktop;
        private readonly DBusConnection _browser;
        private bool _isAwake;

        private FakeAccessibility(TestBus bus, FakeBrowserWindow[] windows)
        {
            _bus = bus;
            _desktop = new DBusConnection(bus.Address);
            _browser = new DBusConnection(bus.Address);
            Windows = windows.ToList();
        }

        public string BusAddress
        {
            get { return _bus.Address; }
        }

        public List<FakeBrowserWindow> Windows { get; }

        /// <summary>The desktop's switch for accessibility, as it is before StepinFlow looks. <see cref="Turn"/> turns it while StepinFlow is open.</summary>
        public bool IsOn { get; set; } = true;

        /// <summary>Where false, the switch is asked about in vain, as on a desktop without at-spi2-core.</summary>
        public bool IsInstalled { get; set; } = true;

        /// <summary>Where true, a program's turn of the switch is refused, as a desktop that keeps it from programs would.</summary>
        public bool RefusesTurns { get; set; }

        /// <summary>How many times a program asked for the switch on, refused or not.</summary>
        public int TimesTurnedOn { get; private set; }

        /// <summary>A browser started while the switch was off is not.</summary>
        public bool IsBrowserOnBus { get; set; } = true;

        /// <summary>The browser ends as it is told to bring a tab to the front, before it answers.</summary>
        public bool EndsAsATabIsChosen { get; set; }

        /// <summary>What the browser is made with: Firefox's, or "Chromium".</summary>
        public string Toolkit { get; set; } = "Gecko";

        /// <summary>The bus's other programs.</summary>
        public List<AccessibleNode> Programs { get; } = new List<AccessibleNode>();

        /// <summary>How each tab was brought to the front, as the method and the node it was asked of.</summary>
        public List<string> Asked { get; } = new List<string>();

        /// <summary>Skips the test where no bus can be made for it, as on Windows.</summary>
        public static async Task<FakeAccessibility> StartAsync(params FakeBrowserWindow[] windows)
        {
            return await StartOnAsync(await TestBus.StartAsync(), windows);
        }

        /// <summary>On a bus the test has other parts of the desktop on too. It goes with this one.</summary>
        public static async Task<FakeAccessibility> StartOnAsync(TestBus bus, params FakeBrowserWindow[] windows)
        {
            FakeAccessibility accessibility = new FakeAccessibility(bus, windows);
            await accessibility._desktop.ConnectAsync();
            await accessibility._browser.ConnectAsync();

            accessibility._desktop.AddMethodHandler(new PathHandler(SWITCH_PATH, false, accessibility.HandleSwitch));
            accessibility._desktop.AddMethodHandler(new PathHandler(ROOT_PATH, false, accessibility.HandleRegistry));
            accessibility._browser.AddMethodHandler(new PathHandler(NODE_PATH.TrimEnd('/'), true, accessibility.HandleBrowser));

            await accessibility._desktop.RequestNameAsync("org.a11y.Bus", RequestNameOptions.None);
            await accessibility._desktop.RequestNameAsync("org.a11y.atspi.Registry", RequestNameOptions.None);

            // Off the thread that reads the connection, which a test asking StepinFlow would block.
            await Task.Yield();
            return accessibility;
        }

        /// <summary>As anyone turns it while StepinFlow is open, with busctl or a screen reader: the desktop says so to whoever listens.</summary>
        public void Turn(bool isOn)
        {
            if (IsOn == isOn)
                return;

            IsOn = isOn;
            SayTurned("IsEnabled", isOn);
        }

        /// <summary>The switch beside it, which has nothing to do with browsers.</summary>
        public void TurnScreenReader(bool isOn)
        {
            SayTurned("ScreenReaderEnabled", isOn);
        }

        /// <summary>The desktop has the browser listed for a moment longer.</summary>
        public void CloseBrowser()
        {
            _browser.Dispose();
        }

        public async ValueTask DisposeAsync()
        {
            _browser.Dispose();
            _desktop.Dispose();
            await _bus.DisposeAsync();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void HandleSwitch(MethodContext context)
        {
            if (!IsInstalled)
            {
                context.ReplyError(SERVICE_UNKNOWN, "The name org.a11y.Bus was not provided by any .service files");
                return;
            }

            Reader arguments = context.Request.GetBodyReader();
            switch (context.Request.MemberAsString)
            {
                case "GetAddress":
                    AccessibilityReplies.Text(context, _bus.Address);
                    break;
                case "Get":
                    AccessibilityReplies.Property(context, IsOn);
                    break;
                case "Set":
                    arguments.ReadString();
                    arguments.ReadString();
                    bool isOn = DBusReplies.Unwrap(arguments.ReadVariantValue()).GetBool();
                    if (isOn)
                        TimesTurnedOn++;

                    if (RefusesTurns)
                    {
                        context.ReplyError(ACCESS_DENIED, "The switch is not for programs to turn.");
                        break;
                    }

                    Turn(isOn);
                    ReplyDone(context);
                    break;
                default:
                    context.ReplyUnknownMethodError();
                    break;
            }
        }

        private void HandleRegistry(MethodContext context)
        {
            if (context.Request.MemberAsString != "GetChildren")
            {
                context.ReplyUnknownMethodError();
                return;
            }

            List<AccessibleNode> programs = Programs.ToList();
            if (IsBrowserOnBus)
                programs.Add(NodeAt("root"));

            AccessibilityReplies.Nodes(context, programs);
        }

        private void HandleBrowser(MethodContext context)
        {
            string[] parts = (context.Request.PathAsString ?? string.Empty).Substring(NODE_PATH.Length).Split('/');
            FakeNode? node = Describe(parts);
            if (node == null)
            {
                context.ReplyError(UNKNOWN_OBJECT, "No such object.");
                return;
            }

            Reader arguments = context.Request.GetBodyReader();
            switch (context.Request.MemberAsString)
            {
                case "GetRole":
                    AccessibilityReplies.Number(context, node.Role);
                    break;
                case "GetChildren" when node.Role == ROLE_FRAME && Toolkit == "Chromium" && !_isAwake:
                    AccessibilityReplies.Nodes(context, [new AccessibleNode { Path = NULL_PATH }]);
                    break;
                case "GetChildren":
                    AccessibilityReplies.Nodes(context, node.Children.Select(NodeAt).ToList());
                    break;
                case "GetRelationSet":
                    _isAwake = true;
                    AccessibilityReplies.Relations(context);
                    break;
                case "GetState":
                    AccessibilityReplies.States(context, node.States);
                    break;
                case "Get":
                    arguments.ReadString();
                    bool isToolkit = arguments.ReadString() == "ToolkitName";
                    AccessibilityReplies.Property(context, isToolkit ? Toolkit : node.Name);
                    break;
                case "GetExtents":
                    AccessibilityReplies.Extents(context, node.Extents);
                    break;
                case "GetText" when node.Text != null:
                    AccessibilityReplies.Text(context, node.Text);
                    break;
                case "SelectChild" when EndsAsATabIsChosen:
                case "DoAction" when EndsAsATabIsChosen:
                    context.DisposesAsynchronously = true;
                    _ = Task.Run(CloseBrowser);
                    break;
                case "SelectChild" when parts.Length == 2 && parts[1] == "tabs" && Windows[WindowOf(parts)].CanSelect:
                    int child = arguments.ReadInt32();
                    Asked.Add($"SelectChild {parts[0]}/tabs {child}");
                    AccessibilityReplies.Whether(context, !Windows[WindowOf(parts)].RefusesToSelect && Choose(Windows[WindowOf(parts)], child - 1));
                    break;
                case "DoAction" when node.Role == ROLE_PAGE_TAB:
                    Asked.Add($"DoAction {string.Join('/', parts)}");
                    AccessibilityReplies.Whether(context, Choose(Windows[WindowOf(parts)], int.Parse(parts[2], CultureInfo.InvariantCulture)));
                    break;
                default:
                    context.ReplyUnknownMethodError();
                    break;
            }
        }

        // A window w0 has its pages w0/page/0 on, each with a field, then its toolbar w0/bar, which
        // holds its tab strip w0/tabs, its address bar w0/address and its find bar w0/find. The strip
        // starts with a button, so a tab's place in it is one past its number: w0/tab/0 on.
        private FakeNode? Describe(string[] parts)
        {
            if (parts[0] == "root")
            {
                List<string> frames = new List<string>();
                for (int i = 0; i < Windows.Count; i++)
                    frames.Add("w" + i);

                return new FakeNode(ROLE_APPLICATION, "Firefox", [], Rectangle.Empty, null, frames);
            }

            int place = WindowOf(parts);
            if (place < 0 || place >= Windows.Count)
                return null;

            FakeBrowserWindow window = Windows[place];
            Rectangle frame = new Rectangle(FakeBrowserWindow.SHADOW_X, FakeBrowserWindow.SHADOW_Y, (int)window.Place.Width, (int)window.Place.Height);
            Rectangle page = new Rectangle(frame.X, PAGE_Y, frame.Width, frame.Bottom - PAGE_Y);
            string id = parts[0];

            // Chromium counts the shadow to its window, and has its page in the screen's pixels.
            if (Toolkit == "Chromium")
            {
                frame = new Rectangle(0, 0, (int)window.Surface.Width, (int)window.Surface.Height);
                page = new Rectangle(page.X * window.Scale, page.Y * window.Scale, page.Width * window.Scale, page.Height * window.Scale);
            }

            switch (parts.Length > 1 ? parts[1] : string.Empty)
            {
                case "":
                    List<string> children = new List<string>();
                    for (int tab = 0; tab < window.Titles.Count; tab++)
                        children.Add($"{id}/page/{tab}");
                    children.Add($"{id}/bar");
                    return new FakeNode(ROLE_FRAME, window.Title + window.AddedToTitle, [], frame, null, children);
                case "page" when parts.Length == 3:
                    int number = int.Parse(parts[2], CultureInfo.InvariantCulture);
                    if (number != window.Front)
                        page.Height += window.HiddenPagesHigherBy;
                    return new FakeNode(ROLE_DOCUMENT_WEB, window.Titles[number], StatesOf(window, parts[2], STATE_SHOWING), page, null, [$"{id}/page/{parts[2]}/field"]);
                case "page":
                    return new FakeNode(ROLE_ENTRY, "Search", [], Rectangle.Empty, "typed into the page", []);
                case "bar":
                    List<string> controls = [$"{id}/tabs", $"{id}/address"];
                    if (window.HasList)
                        controls.Insert(1, $"{id}/list");
                    if (window.FoundInPage != null)
                        controls.Add($"{id}/find");
                    return new FakeNode(ROLE_TOOL_BAR, string.Empty, [], Rectangle.Empty, null, controls);
                case "list":
                    return new FakeNode(ROLE_COMBO_BOX, "Profile", [], Rectangle.Empty, null, []);
                case "tabs" when parts.Length == 3:
                    return new FakeNode(ROLE_PUSH_BUTTON, "Firefox View", [], Rectangle.Empty, null, []);
                case "tabs":
                    List<string> strip = [$"{id}/tabs/view"];
                    for (int tab = 0; tab < window.Titles.Count; tab++)
                        strip.Add($"{id}/tab/{tab}");
                    return new FakeNode(ROLE_PAGE_TAB_LIST, string.Empty, [], Rectangle.Empty, null, strip);
                case "tab":
                    return new FakeNode(ROLE_PAGE_TAB, window.Titles[int.Parse(parts[2], CultureInfo.InvariantCulture)], StatesOf(window, parts[2], STATE_SELECTED), Rectangle.Empty, null, []);
                case "address":
                    return new FakeNode(window.HasPlainAddressBar ? ROLE_ENTRY : ROLE_COMBO_BOX, "Search or enter address", [], Rectangle.Empty, window.Addresses[window.Front], []);
                case "find":
                    return new FakeNode(ROLE_ENTRY, "Find in page", [], Rectangle.Empty, window.FoundInPage, []);
                default:
                    return null;
            }
        }

        // The front tab's page shows and its tab is selected.
        private static int[] StatesOf(FakeBrowserWindow window, string tab, int frontState)
        {
            if (window.SaysFront && int.Parse(tab, CultureInfo.InvariantCulture) == window.Front)
                return [frontState];

            return [];
        }

        // -1 for a path that is not a window's: "w2" is 2.
        private static int WindowOf(string[] parts)
        {
            if (parts[0].Length < 2 || parts[0][0] != 'w' || !int.TryParse(parts[0].AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                return -1;

            return number;
        }

        private static bool Choose(FakeBrowserWindow window, int tab)
        {
            if (tab < 0 || tab >= window.Titles.Count)
                return false;

            window.Front = tab;
            return true;
        }

        // As the desktop does after each turn of a switch.
        private void SayTurned(string name, bool isOn)
        {
            using MessageWriter writer = _desktop.GetMessageWriter();
            writer.WriteSignalHeader(null, SWITCH_PATH, "org.freedesktop.DBus.Properties", "PropertiesChanged", "sa{sv}as");
            writer.WriteString("org.a11y.Status");
            writer.WriteDictionary(new Dictionary<string, VariantValue> { { name, VariantValue.Bool(isOn) } });
            ArrayStart invalidated = writer.WriteArrayStart(DBusType.String);
            writer.WriteArrayEnd(invalidated);
            _desktop.TrySendMessage(writer.CreateMessage());
        }

        private AccessibleNode NodeAt(string path)
        {
            return new AccessibleNode { BusName = _browser.UniqueName ?? string.Empty, Path = NODE_PATH + path };
        }

        private static void ReplyDone(MethodContext context)
        {
            using MessageWriter writer = context.CreateReplyWriter(null);
            context.Reply(writer.CreateMessage());
        }


        // ================================================================
        // Private types
        // ================================================================

        // What one node says of itself. Its children are named by their paths below NODE_PATH.
        private sealed record FakeNode(uint Role, string Name, int[] States, Rectangle Extents, string? Text, List<string> Children);
    }
}
