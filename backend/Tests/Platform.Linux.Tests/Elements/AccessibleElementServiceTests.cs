using Core.Models.Business;
using Core.Ports;
using Platform.Linux.DBus;
using Platform.Linux.Elements;
using Platform.Linux.Models;
using Platform.Linux.Processes;
using Platform.Linux.Tests.Browser;
using Platform.Linux.Windowing;
using Platform.Linux.Windowing.Models;
using System.Drawing;
using Tests.Shared.Ports;

namespace Platform.Linux.Tests.Elements
{
    /// <summary>
    /// What a press landed on, read over AT-SPI, with <see cref="FakeProgram"/> for the program pressed
    /// and the window manager's side handed its window.
    /// </summary>
    public sealed class AccessibleElementServiceTests : BaseAccessibleElementServiceTests, IAsyncDisposable
    {
        // AT-SPI's numbers for them.
        private const uint ROLE_CHECK_BOX = 7;
        private const uint ROLE_COMBO_BOX = 11;
        private const uint ROLE_FILLER = 20;
        private const uint ROLE_FRAME = 23;
        private const uint ROLE_LABEL = 29;
        private const uint ROLE_LIST_ITEM = 32;
        private const uint ROLE_PAGE_TAB = 37;
        private const uint ROLE_PAGE_TAB_LIST = 38;
        private const uint ROLE_PANEL = 39;
        private const uint ROLE_PASSWORD_TEXT = 40;
        private const uint ROLE_PUSH_BUTTON = 43;
        private const uint ROLE_RADIO_BUTTON = 44;
        private const uint ROLE_TOGGLE_BUTTON = 62;
        private const uint ROLE_ENTRY = 79;
        private const uint ROLE_SECTION = 85;
        private const uint ROLE_DOCUMENT_WEB = 95;
        private const uint ROLE_STATIC = 116;
        private const uint ROLE_SWITCH = 130;
        private const int STATE_CHECKED = 4;
        private const int STATE_ENABLED = 8;
        private const int STATE_EXPANDABLE = 9;
        private const int STATE_PRESSED = 20;
        private const int STATE_SELECTED = 23;
        private const int STATE_SHOWING = 25;
        private const int STATE_READ_ONLY = 43;

        // One monitor at its own size, and one beside it at twice its size.
        private static readonly IReadOnlyList<SharedMonitor> MONITORS =
        [
            new SharedMonitor { DeviceId = "DP-1", IsPrimary = true, LogicalBounds = new Rectangle(0, 0, 1920, 1080), Bounds = new Rectangle(0, 0, 1920, 1080) },
            new SharedMonitor { DeviceId = "eDP-1", LogicalBounds = new Rectangle(1920, 0, 1280, 720), Bounds = new Rectangle(1920, 0, 2560, 1440) },
        ];

        private PressedProgram? _opened;

        public async ValueTask DisposeAsync()
        {
            if (_opened != null)
                await _opened.DisposeAsync();
        }

        protected override async Task<(IAccessibleElementService Elements, Rectangle AddToCart, Rectangle Pay)> OpenAsync()
        {
            _opened = await PressedProgram.StartAsync("gtk", 1, Window(
                Part(ROLE_PUSH_BUTTON, "Add to cart", 40, 40, 120, 30), Part(ROLE_PUSH_BUTTON, "Pay", 40, 200, 90, 40)));

            return (_opened.Elements, _opened.PlaceOf(40, 40, 120, 30), _opened.PlaceOf(40, 200, 90, 40));
        }


        // ================================================================
        // Naming
        // ================================================================

        [Theory]
        [InlineData("gtk", 1)]
        [InlineData("gtk", 2)]
        [InlineData("Qt", 1)]
        [InlineData("Qt", 2)]
        public async Task A_press_names_what_is_there_and_what_it_sits_in(string toolkit, int scale)
        {
            FakePart button = Part(ROLE_PUSH_BUTTON, "Add\n  to cart", 40, 40, 120, 30);
            await using PressedProgram program = await PressedProgram.StartAsync(toolkit, scale, Window(
                Part(ROLE_PANEL, "Shipping", 20, 20, 400, 300, Part(ROLE_FILLER, string.Empty, 30, 30, 380, 280, button))));

            program.Press(100, 55).ShouldBe("button \"Add to cart\", in group \"Shipping\", in window \"Checkout\"");
            program.Press(160, 55).ShouldBe("pane \"\", in group \"Shipping\", in window \"Checkout\"");
        }

        // The words in a page's button are a part of their own.
        [Theory]
        [InlineData("Chromium", 1)]
        [InlineData("Chromium", 2)]
        [InlineData("Gecko", 1)]
        [InlineData("Gecko", 2)]
        public async Task A_browser_names_what_is_in_its_page_and_its_own_controls(string toolkit, int scale)
        {
            await using PressedProgram program = await PressedProgram.StartAsync(toolkit, scale, Browser(
                Part(ROLE_PUSH_BUTTON, "Add to cart", 40, 100, 120, 30, Part(ROLE_STATIC, "cart", 90, 105, 40, 20)),
                Part(ROLE_SECTION, "Offers", 200, 100, 300, 100, Part(ROLE_STATIC, "Today only", 210, 110, 100, 20))));

            program.Press(100, 115).ShouldBe("button \"Add to cart\", in document \"Shop page\", in window \"Shop\"");
            program.Press(220, 120).ShouldBe("text \"Today only\", in group \"Offers\", in document \"Shop page\", in window \"Shop\"");
            program.Press(700, 500).ShouldBe("document \"Shop page\", in window \"Shop\"");
            program.Press(30, 30).ShouldBe("button \"Reload\", in window \"Shop\"");
        }

        // Whichever pixels its program counts in.
        [Theory]
        [InlineData("gtk", 1)]
        [InlineData("gtk", 2)]
        [InlineData("Qt", 2)]
        [InlineData("Chromium", 1)]
        [InlineData("Chromium", 2)]
        [InlineData("Gecko", 2)]
        public async Task Its_edges_are_where_it_is_on_the_screen(string toolkit, int scale)
        {
            await using PressedProgram program = await PressedProgram.StartAsync(toolkit, scale, Browser(
                Part(ROLE_PUSH_BUTTON, "Add to cart", 40, 100, 120, 30, Part(ROLE_STATIC, "cart", 90, 105, 40, 20))));

            program.EdgesAt(100, 115).ShouldBe(new Rectangle(40 * scale, 100 * scale, 120 * scale, 30 * scale));
            program.EdgesAt(30, 30).ShouldBe(new Rectangle(10 * scale, 10 * scale, 40 * scale, 40 * scale));
        }

        [Theory]
        [InlineData("gtk", ROLE_PUSH_BUTTON, new int[0], "button \"It\", not enabled")]
        [InlineData("gtk", ROLE_PASSWORD_TEXT, new[] { STATE_ENABLED }, "text field \"It\", a password")]
        [InlineData("gtk", ROLE_CHECK_BOX, new[] { STATE_ENABLED, STATE_CHECKED }, "check box \"It\", ticked")]
        [InlineData("gtk", ROLE_RADIO_BUTTON, new[] { STATE_ENABLED }, "radio button \"It\", not ticked")]
        [InlineData("gtk", ROLE_LIST_ITEM, new[] { STATE_ENABLED, STATE_CHECKED }, "list item \"It\"")]
        [InlineData("gtk", ROLE_SWITCH, new[] { STATE_ENABLED, STATE_CHECKED }, "button \"It\", ticked")]
        [InlineData("gtk", 131u, new[] { STATE_ENABLED }, " \"It\"")]
        [InlineData("Qt", ROLE_CHECK_BOX, new[] { STATE_ENABLED, STATE_PRESSED }, "check box \"It\", not ticked")]
        [InlineData("Qt", ROLE_TOGGLE_BUTTON, new[] { STATE_ENABLED, STATE_PRESSED }, "button \"It\", not ticked")]
        [InlineData("Gecko", ROLE_TOGGLE_BUTTON, new[] { STATE_ENABLED, STATE_PRESSED }, "button \"It\", ticked")]
        [InlineData("Chromium", ROLE_TOGGLE_BUTTON, new[] { STATE_ENABLED, STATE_EXPANDABLE }, "button \"It\"")]
        [InlineData("Chromium", ROLE_ENTRY, new[] { STATE_READ_ONLY }, "text field \"It\"")]
        public async Task What_it_is_and_how_it_stands_are_said_as_on_Windows(string toolkit, uint role, int[] states, string said)
        {
            FakePart part = Part(role, "It", 40, 40, 120, 30);
            part.States = states.ToList();
            await using PressedProgram program = await PressedProgram.StartAsync(toolkit, 1, Window(part));

            program.Press(100, 55).ShouldBe(said + ", in window \"Checkout\"");
        }

        // An empty field gives no text whatever placeholder it shows, or a line break, and a combo box that
        // only lists refuses.
        [Theory]
        [InlineData(ROLE_ENTRY, "", false)]
        [InlineData(ROLE_ENTRY, "\n", false)]
        [InlineData(ROLE_ENTRY, "John Smith", true)]
        [InlineData(ROLE_COMBO_BOX, null, true)]
        [InlineData(ROLE_PUSH_BUTTON, null, false)]
        public async Task Only_a_field_with_something_in_it_is_filled(uint role, string? text, bool isFilled)
        {
            FakePart part = Part(role, "It", 40, 40, 120, 30);
            part.Text = text;
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, Window(part));

            program.ElementAt(60, 60).ShouldNotBeNull().IsFilled.ShouldBe(isFilled);
        }

        // GTK 3 has the page in the tab, and a hidden one's far off the screen. In a browser a tab's words are.
        [Fact]
        public async Task What_is_on_a_notebooks_page_is_named_and_is_not_its_tab()
        {
            FakePart first = Part(ROLE_PAGE_TAB, "First", 0, 0, 100, 30,
                Part(ROLE_FILLER, string.Empty, 0, 30, 800, 570, Part(ROLE_LABEL, "Total", 20, 50, 100, 20), Part(ROLE_PUSH_BUTTON, "Pay", 20, 80, 100, 30)));
            FakePart second = Part(ROLE_PAGE_TAB, "Second", 100, 0, 100, 30, Part(ROLE_PUSH_BUTTON, "Hidden", int.MinValue, int.MinValue, 800, 570));
            first.States.Add(STATE_SELECTED);
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, Window(Part(ROLE_PAGE_TAB_LIST, string.Empty, 0, 0, 800, 600, first, second)));

            program.Press(50, 95).ShouldBe("button \"Pay\", in tab item \"First\", in window \"Checkout\"");
            program.Press(50, 60).ShouldBe("text \"Total\", in tab item \"First\", in window \"Checkout\"");
            program.Press(50, 15).ShouldBe("tab item \"First\", in window \"Checkout\"");
            program.Press(150, 15).ShouldBe("tab item \"Second\", in window \"Checkout\"");
        }

        [Fact]
        public async Task Where_no_tab_says_it_is_the_one_in_front_only_the_notebook_is_named()
        {
            FakePart tab = Part(ROLE_PAGE_TAB, "First", 0, 0, 100, 30, Part(ROLE_PUSH_BUTTON, "Pay", 20, 80, 100, 30));
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, Window(Part(ROLE_PAGE_TAB_LIST, "Order", 0, 0, 800, 600, tab)));

            program.Press(50, 95).ShouldBe("tab \"Order\", in window \"Checkout\"");
        }

        // As of a program that has something in itself, which would go on for ever.
        [Fact]
        public async Task Parts_in_parts_are_followed_only_so_deep()
        {
            FakePart part = Part(ROLE_PANEL, "Level 30", 0, 0, 800, 600);
            for (int level = 29; level > 0; level--)
                part = Part(ROLE_PANEL, "Level " + level, 0, 0, 800, 600, part);

            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, Window(part));

            program.Press(50, 50).ShouldStartWith("group \"Level 24\", in group \"Level 23\"");
        }

        [Fact]
        public async Task A_press_on_the_words_of_a_browsers_tab_is_one_on_the_tab()
        {
            await using PressedProgram program = await PressedProgram.StartAsync("Gecko", 1, Window(
                Part(ROLE_PAGE_TAB_LIST, string.Empty, 0, 0, 800, 40, Part(ROLE_PAGE_TAB, "Shop", 0, 0, 200, 40, Part(ROLE_LABEL, "Shop", 40, 10, 100, 20)))));

            program.Press(80, 20).ShouldBe("tab item \"Shop\", in window \"Checkout\"");
        }


        // ================================================================
        // A page on its way
        // ================================================================

        // Each of a window's pages is in the same place.
        [Fact]
        public async Task The_page_of_a_tab_switched_away_from_is_passed_over()
        {
            FakePart window = Browser(Part(ROLE_PUSH_BUTTON, "Add to cart", 40, 100, 120, 30));
            FakePart hidden = Part(ROLE_DOCUMENT_WEB, "News", 0, 60, 800, 540, Part(ROLE_PUSH_BUTTON, "Subscribe", 40, 100, 120, 30));
            hidden.States = [STATE_ENABLED];
            window.Parts.Add(Part(ROLE_PANEL, string.Empty, 0, 60, 800, 540, hidden));
            await using PressedProgram program = await PressedProgram.StartAsync("Chromium", 1, window);

            program.Press(100, 115).ShouldBe("button \"Add to cart\", in document \"Shop page\", in window \"Shop\"");
        }

        [Fact]
        public async Task A_page_that_is_not_there_yet_is_asked_again()
        {
            await using PressedProgram program = await PressedProgram.StartAsync("Chromium", 1, Browser(Part(ROLE_PUSH_BUTTON, "Add to cart", 40, 100, 120, 30)));
            program.Program.PageComesAt = 4;

            program.Press(100, 115).ShouldBe("button \"Add to cart\", in document \"Shop page\", in window \"Shop\"");
        }

        // It is no longer asked than a click takes: what is there after that is not what was pressed.
        [Fact]
        public async Task A_page_that_does_not_come_is_let_go()
        {
            await using PressedProgram program = await PressedProgram.StartAsync("Chromium", 1, Browser());
            program.Program.PageComesAt = int.MaxValue;

            program.Press(100, 115).ShouldBe("nothing");
            program.Program.TimesAsked.ShouldBe(10);
        }


        // ================================================================
        // Its window
        // ================================================================

        // A program has its window alone, or all it paints with the shadow around it, and can be a pixel
        // off by rounding. One in pixels of another size cannot be placed.
        [Theory]
        [InlineData(0, 0, 800, 600, true, "button \"Save\"")]
        [InlineData(0, 0, 801, 601, true, "button \"Save\"")]
        [InlineData(0, 0, 802, 600, true, "nothing")]
        [InlineData(0, 0, 800, 602, true, "nothing")]
        [InlineData(26, 23, 800, 600, false, "button \"Save\"")]
        [InlineData(0, 0, 852, 646, true, "button \"Save\"")]
        [InlineData(0, 0, 852, 646, false, "nothing")]
        [InlineData(0, 0, 1600, 1200, true, "nothing")]
        public async Task A_window_is_placed_by_the_size_its_program_has_of_it(int x, int y, int width, int height, bool saysSurface, string said)
        {
            // The button is 40 pixels in from the window's corner, wherever its program has that.
            int cornerX = x + (width - 800) / 2;
            int cornerY = y + (height - 600) / 2;
            FakePart window = Part(ROLE_FRAME, string.Empty, x, y, width, height, Part(ROLE_PUSH_BUTTON, "Save", cornerX + 40, cornerY + 40, 120, 30));
            window.Name = "Checkout";

            DesktopWindow desktop = DesktopWindowOf(window, 1);
            desktop.Inside = new RectangleF(100, 100, 800, 600);
            desktop.Outside = desktop.Inside;
            desktop.Surface = saysSurface ? RectangleF.Inflate(desktop.Inside, 26, 23) : RectangleF.Empty;
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, [window], [desktop]);

            program.Press(60, 60).Split(", ")[0].ShouldBe(said);
            if (said != "nothing")
                program.EdgesAt(60, 60).ShouldBe(new Rectangle(40, 40, 120, 30));
        }

        // The shadow is in the desktop's pixels, and what is pressed in the screen's.
        [Fact]
        public async Task One_with_a_shadow_is_placed_on_a_monitor_at_twice_its_size_too()
        {
            FakePart window = Part(ROLE_FRAME, "Checkout", 0, 0, 852, 646, Part(ROLE_PUSH_BUTTON, "Save", 26 + 40, 23 + 40, 120, 30));
            DesktopWindow desktop = DesktopWindowOf(window, 2);
            desktop.Inside = new RectangleF(2000, 100, 800, 600);
            desktop.Outside = desktop.Inside;
            desktop.Surface = RectangleF.Inflate(desktop.Inside, 26, 23);
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 2, [window], [desktop]);

            program.Press(60, 60).ShouldBe("button \"Save\", in window \"Checkout\"");
            program.EdgesAt(60, 60).ShouldBe(new Rectangle(80, 80, 240, 60));
        }

        [Fact]
        public async Task A_title_bar_a_menu_and_the_desktop_are_no_ones_to_ask()
        {
            FakePart window = Window(Part(ROLE_PUSH_BUTTON, "Save", 0, 0, 800, 600));
            DesktopWindow desktop = DesktopWindowOf(window, 1);
            desktop.Outside = new RectangleF(100, 70, 800, 630);
            DesktopWindow menu = new DesktopWindow { Id = "menu", ProcessId = Environment.ProcessId, Outside = new RectangleF(200, 200, 50, 50), Inside = new RectangleF(200, 200, 50, 50) };
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, [window], [desktop, menu]);

            program.Press(50, 50).ShouldBe("button \"Save\", in window \"Checkout\"");
            program.Press(50, -10).ShouldBe("nothing");
            program.Press(120, 120).ShouldBe("nothing");
            program.Press(900, 700).ShouldBe("nothing");
        }

        [Theory]
        [InlineData(800, "nothing")]
        [InlineData(700, "button \"First\"")]
        public async Task Two_windows_of_one_title_are_told_apart_by_their_size_or_not_at_all(int width, string said)
        {
            FakePart first = Window(Part(ROLE_PUSH_BUTTON, "First", 0, 0, 800, 600));
            FakePart second = Window(Part(ROLE_PUSH_BUTTON, "Second", 0, 0, 800, 600));
            second.Place = new Rectangle(0, 0, width, 600);
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, [first, second], [DesktopWindowOf(first, 1)]);

            program.Press(50, 50).Split(", ")[0].ShouldBe(said);
        }

        // Qt can have the program in the title and not in the name. A Flatpak's program is on the bus as
        // another process, so there only the whole title will do.
        [Theory]
        [InlineData("Checkout", true, "button \"Save\"")]
        [InlineData("Checkout — Shop", true, "button \"Save\"")]
        [InlineData("Checkout", false, "button \"Save\"")]
        [InlineData("Checkout — Shop", false, "nothing")]
        public async Task A_window_is_found_by_its_process_and_title(string title, bool isItsProcess, string said)
        {
            FakePart window = Window(Part(ROLE_PUSH_BUTTON, "Save", 0, 0, 800, 600));
            DesktopWindow desktop = DesktopWindowOf(window, 1);
            desktop.Title = title;
            if (!isItsProcess)
                desktop.ProcessId = Environment.ProcessId + 1;

            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, [window], [desktop]);

            program.Press(50, 50).Split(", ")[0].ShouldBe(said);
        }

        // As a program's tooltip, beside its window.
        [Fact]
        public async Task A_window_without_a_name_is_not_taken_for_one_with_a_title()
        {
            FakePart nameless = Window(Part(ROLE_PUSH_BUTTON, "Other", 0, 0, 800, 600));
            nameless.Name = string.Empty;
            FakePart window = Window(Part(ROLE_PUSH_BUTTON, "Save", 0, 0, 800, 600));
            DesktopWindow desktop = DesktopWindowOf(window, 1);
            desktop.Title = "Checkout — Shop";
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, [nameless, window], [desktop]);

            program.Press(50, 50).ShouldBe("button \"Save\", in window \"Checkout\"");
        }

        [Fact]
        public async Task Nor_is_one_with_a_name_taken_for_one_without_a_title()
        {
            FakePart window = Window(Part(ROLE_PUSH_BUTTON, "Save", 0, 0, 800, 600));
            DesktopWindow desktop = DesktopWindowOf(window, 1);
            desktop.Title = string.Empty;
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, [window], [desktop]);

            program.Press(50, 50).ShouldBe("nothing");
        }

        // GTK 4 has its parts further up and left than they are drawn.
        [Fact]
        public async Task Nothing_is_said_of_a_GTK_4_program()
        {
            await using PressedProgram program = await PressedProgram.StartAsync("GTK", 1, Window(Part(ROLE_PUSH_BUTTON, "Save", 0, 0, 800, 600)));

            program.Press(50, 50).ShouldBe("nothing");
        }

        // As a button that its own press takes out of the window.
        [Fact]
        public async Task What_sits_in_nothing_any_more_is_named_all_the_same()
        {
            FakePart button = Part(ROLE_PUSH_BUTTON, "Save", 0, 0, 800, 600);
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, Window(button));
            button.Parent = null;

            program.Press(50, 50).ShouldBe("button \"Save\"");
        }

        [Fact]
        public async Task What_is_gone_as_it_is_asked_about_is_not_named()
        {
            FakePart button = Part(ROLE_PUSH_BUTTON, "Save", 0, 0, 800, 600);
            button.IsGone = true;
            await using PressedProgram program = await PressedProgram.StartAsync("gtk", 1, Window(button));

            program.Press(50, 50).ShouldBe("nothing");
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static FakePart Part(uint role, string name, int x, int y, int width, int height, params FakePart[] parts)
        {
            return new FakePart { Role = role, Name = name, Place = new Rectangle(x, y, width, height), Parts = parts.ToList() };
        }

        private static FakePart Window(params FakePart[] parts)
        {
            return Part(ROLE_FRAME, "Checkout", 0, 0, 800, 600, parts);
        }

        // Its own button, and a page of these. An empty panel lies over the page in Chromium's, which its
        // window answers with.
        private static FakePart Browser(params FakePart[] parts)
        {
            FakePart page = Part(ROLE_DOCUMENT_WEB, "Shop page", 0, 60, 800, 540, parts);
            return Part(ROLE_FRAME, "Shop", 0, 0, 800, 600, Part(ROLE_PUSH_BUTTON, "Reload", 10, 10, 40, 40), Part(ROLE_PANEL, string.Empty, 0, 60, 800, 540, page));
        }

        // On the first monitor, or on the second where the scale is its.
        private static DesktopWindow DesktopWindowOf(FakePart window, int scale)
        {
            RectangleF place = new RectangleF(scale == 1 ? 100 : 2000, 100, window.Place.Width, window.Place.Height);
            return new DesktopWindow { Id = "window", ProcessId = Environment.ProcessId, Title = window.Name, Outside = place, Inside = place, Surface = place };
        }

        private static string Said(AccessibleElement? element)
        {
            if (element == null)
                return "nothing";

            List<string> said = [$"{element.Role} \"{element.Name}\""];
            if (element.IsPassword)
                said.Add("a password");
            if (!element.IsEnabled)
                said.Add("not enabled");
            if (element.IsChecked != null)
                said.Add(element.IsChecked.Value ? "ticked" : "not ticked");

            said.AddRange(element.Inside.Select(x => $"in {x.Role} \"{x.Name}\""));
            return string.Join(", ", said);
        }


        // ================================================================
        // Private types
        // ================================================================

        // A program on a bus of the test's own, its windows on the test's desktop, and StepinFlow's end of both.
        private sealed class PressedProgram : IAsyncDisposable
        {
            private readonly FakeAccessibility _accessibility;
            private readonly AccessibilityBus _bus;
            private readonly Point _corner;
            private readonly int _scale;

            private PressedProgram(FakeAccessibility accessibility, FakeProgram program, int scale, DesktopWindow[] windows)
            {
                _accessibility = accessibility;
                _bus = new AccessibilityBus(accessibility.BusAddress);
                _scale = scale;

                WindowService service = new WindowService(new WindowsScript(windows), new ProcessTable("/nowhere"), () => MONITORS, TimeProvider.System);
                Elements = new AccessibleElementService(service, _bus);
                _corner = service.BoundsOf(windows[0], ignoreWindowBorders: true).Location;
                Program = program;
            }

            public FakeProgram Program { get; }
            public AccessibleElementService Elements { get; }

            public static Task<PressedProgram> StartAsync(string toolkit, int scale, FakePart window)
            {
                return StartAsync(toolkit, scale, [window], [DesktopWindowOf(window, scale)]);
            }

            /// <summary>The desktop's windows, from the bottom one up.</summary>
            public static async Task<PressedProgram> StartAsync(string toolkit, int scale, FakePart[] windows, DesktopWindow[] desktop)
            {
                // What its window answers with where its page is.
                if (toolkit == "Chromium")
                    windows[0].Parts.AddRange(windows[0].Parts.Where(x => x.Role == ROLE_PANEL).Select(x => new FakePart { Role = x.Role, Place = x.Place }).ToList());

                FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
                FakeProgram program = await FakeProgram.StartAsync(accessibility, toolkit, scale, windows);
                return new PressedProgram(accessibility, program, scale, desktop);
            }

            /// <summary>Where a place in its first window is on the screen, on the monitor at 100%.</summary>
            public Rectangle PlaceOf(int x, int y, int width, int height)
            {
                return new Rectangle(_corner.X + x, _corner.Y + y, width, height);
            }

            /// <summary>What a press there landed on, in the desktop's pixels from the inside of its first window.</summary>
            public AccessibleElement? ElementAt(int x, int y)
            {
                return Elements.ElementAt(new Point(_corner.X + x * _scale, _corner.Y + y * _scale));
            }

            /// <summary>The same in words.</summary>
            public string Press(int x, int y)
            {
                return Said(ElementAt(x, y));
            }

            /// <summary>The edges of what a press there landed on, in the screen's pixels from the same corner.</summary>
            public Rectangle EdgesAt(int x, int y)
            {
                Rectangle edges = ElementAt(x, y).ShouldNotBeNull().Bounds;
                edges.Offset(-_corner.X, -_corner.Y);
                return edges;
            }

            public async ValueTask DisposeAsync()
            {
                _bus.Dispose();
                Program.Dispose();
                await _accessibility.DisposeAsync();
            }
        }

        // The window manager's side: the top one at a point.
        private sealed class WindowsScript : IWindowScript
        {
            private readonly DesktopWindow[] _windows;

            public WindowsScript(DesktopWindow[] windows)
            {
                _windows = windows;
            }

            public List<DesktopWindow> Ask(WindowRequest request)
            {
                return _windows.Where(x => x.Outside.Contains((float)request.X, (float)request.Y)).TakeLast(1).ToList();
            }
        }
    }
}
