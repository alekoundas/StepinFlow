using Core.Models.Business;
using Platform.Linux.Browser;
using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.Processes;
using Platform.Linux.Windowing;
using Platform.Linux.Windowing.Enums;
using Platform.Linux.Windowing.Models;
using System.Drawing;

namespace Platform.Linux.Tests.Browser
{
    /// <summary>
    /// A browser's tabs read over AT-SPI, with <see cref="FakeAccessibility"/> for the desktop's
    /// accessibility and the browser on it, and the window manager's side handed the same windows.
    /// </summary>
    public sealed class BrowserTabServiceTests
    {
        // One monitor at its own size, and one beside it at twice its size.
        private static readonly IReadOnlyList<SharedMonitor> MONITORS =
        [
            new SharedMonitor { DeviceId = "DP-1", IsPrimary = true, LogicalBounds = new Rectangle(0, 0, 1920, 1080), Bounds = new Rectangle(0, 0, 1920, 1080) },
            new SharedMonitor { DeviceId = "eDP-1", LogicalBounds = new Rectangle(1920, 0, 1280, 720), Bounds = new Rectangle(1920, 0, 2560, 1440) },
        ];

        // A folder that is not there, so no process has a name and the windows go by their class.
        private static readonly string NO_PROCESSES = Path.Combine(Path.GetTempPath(), "sflw-no-proc-" + Guid.NewGuid().ToString("N"));


        // ================================================================
        // Reading
        // ================================================================

        [Fact]
        public async Task The_address_is_the_windows_own_address_bar_and_never_a_field_in_a_page()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"] },
                new FakeBrowserWindow { Titles = ["Wikipedia"], Addresses = ["www.wikipedia.org"] });
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            IReadOnlyList<SystemWindow> open = windows.ListWindows();

            tabs.Read(open[0].Handle).Address.ShouldBe("example.org");
            tabs.Read(open[1].Handle).Address.ShouldBe("www.wikipedia.org");
        }

        [Fact]
        public async Task The_tabs_are_counted_in_strip_order_and_the_front_one_is_known()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["One", "Two", "Three"], Addresses = ["one.org", "two.org", "three.org"], Front = 1 });
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            BrowserWindow read = tabs.Read(windows.ListWindows()[0].Handle);

            read.TabCount.ShouldBe(3);
            read.FrontTab.ShouldBe(1);
        }

        // A Flatpak's program reaches the accessibility bus through a go-between of another process.
        [Fact]
        public async Task A_Flatpak_browser_is_found_by_its_windows_title()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"], ProcessId = Environment.ProcessId + 1 });
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            tabs.Read(windows.ListWindows()[0].Handle).Address.ShouldBe("example.org");
        }

        [Fact]
        public async Task A_browser_that_adds_its_profile_to_the_title_is_found()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"], AddedToTitle = " - Work" });
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            tabs.Read(windows.ListWindows()[0].Handle).Address.ShouldBe("example.org");
        }


        // ================================================================
        // Bringing a tab to the front
        // ================================================================

        [Fact]
        public async Task A_tab_is_chosen_by_its_strip_at_its_place_among_the_strips_children()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["One", "Two", "Three"], Addresses = ["one.org", "two.org", "three.org"] });
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            WindowHandle window = windows.ListWindows()[0].Handle;
            tabs.SelectTab(window, 2).ShouldBeTrue();

            accessibility.Asked.ShouldBe(["SelectChild w0/tabs 3"]);
            tabs.Read(window).FrontTab.ShouldBe(2);
            tabs.Read(window).Address.ShouldBe("three.org");
        }

        [Fact]
        public async Task A_tab_is_pressed_where_its_strip_cannot_choose()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["One", "Two"], Addresses = ["one.org", "two.org"], CanSelect = false });
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            WindowHandle window = windows.ListWindows()[0].Handle;
            tabs.SelectTab(window, 1).ShouldBeTrue();

            accessibility.Asked.ShouldBe(["DoAction w0/tab/1"]);
            tabs.Read(window).Address.ShouldBe("two.org");
            tabs.SelectTab(window, 2).ShouldBeFalse();
        }


        // ================================================================
        // The page
        // ================================================================

        // The page starts 85 pixels below the window's corner in both of the probe's browsers.
        [Fact]
        public async Task The_page_is_where_the_window_is_with_the_page_where_it_is_in_the_window()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"], Place = new RectangleF(100, 20, 1280, 1000) });
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            tabs.Read(windows.ListWindows()[0].Handle).Page.ShouldBe(new Rectangle(100, 105, 1280, 915));
        }

        [Fact]
        public async Task On_a_monitor_at_twice_its_size_the_page_is_in_its_physical_pixels()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"], Place = new RectangleF(2000, 100, 1000, 600) });
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            tabs.Read(windows.ListWindows()[0].Handle).Page.ShouldBe(new Rectangle(2080, 370, 2000, 1030));
        }

        // Its window describes nothing until it is asked for relations.
        [Theory]
        [InlineData(100, 20, 1, 100, 105, 1000, 515)]
        [InlineData(2000, 100, 2, 2080, 370, 2000, 1030)]
        public async Task Chromium_is_woken_and_its_page_placed_too(int x, int y, int scale, int left, int top, int width, int height)
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["One", "Two"], Addresses = ["one.org", "two.org"], Place = new RectangleF(x, y, 1000, 600), Scale = scale });
            accessibility.Toolkit = "Chromium";
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            BrowserWindow read = tabs.Read(windows.ListWindows()[0].Handle);

            read.TabCount.ShouldBe(2);
            read.Page.ShouldBe(new Rectangle(left, top, width, height));
        }

        // GNOME executes a newer extension from the next sign-in, and an older one does not say.
        [Fact]
        public async Task Where_the_desktop_does_not_say_what_Chromium_paints_its_page_is_not_known()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"] });
            accessibility.Toolkit = "Chromium";
            WindowService windows = WindowsOf(accessibility, saysSurface: false);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            BrowserWindow read = tabs.Read(windows.ListWindows()[0].Handle);

            read.Address.ShouldBe("example.org");
            read.Page.ShouldBe(Rectangle.Empty);
        }


        // ================================================================
        // The switch
        // ================================================================

        // A browser looks at the switch as it starts, so one started while it was off is not on the
        // bus until it is started again. Turning the switch is browser tabs' permission's.
        [Fact]
        public async Task A_read_leaves_the_switch_alone_and_a_browser_not_on_the_bus_has_nothing_to_read()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"] });
            accessibility.IsOn = false;
            accessibility.IsBrowserOnBus = false;
            WindowService windows = WindowsOf(accessibility);
            using AccessibilityBus bus = new AccessibilityBus(accessibility.BusAddress);
            BrowserTabService tabs = new BrowserTabService(windows, bus);

            WindowHandle window = windows.ListWindows()[0].Handle;

            BrowserWindow read = tabs.Read(window);
            (read.Address, read.Page, read.TabCount, read.FrontTab).ShouldBe((null, Rectangle.Empty, 0, -1));
            tabs.SelectTab(window, 0).ShouldBeFalse();
            accessibility.IsOn.ShouldBeFalse();

            accessibility.IsOn = true;
            accessibility.IsBrowserOnBus = true;
            tabs.Read(window).Address.ShouldBe("example.org");
            accessibility.TimesTurnedOn.ShouldBe(0);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static WindowService WindowsOf(FakeAccessibility accessibility, bool saysSurface = true)
        {
            return new WindowService(new BrowserWindowScript(accessibility.Windows, saysSurface), new ProcessTable(NO_PROCESSES), () => MONITORS, TimeProvider.System);
        }


        // ================================================================
        // Private types
        // ================================================================

        // The window manager's side: the fake's windows, each titled by its front tab.
        private sealed class BrowserWindowScript : IWindowScript
        {
            private readonly List<FakeBrowserWindow> _windows;
            private readonly bool _saysSurface;

            public BrowserWindowScript(List<FakeBrowserWindow> windows, bool saysSurface)
            {
                _windows = windows;
                _saysSurface = saysSurface;
            }

            public List<DesktopWindow> Ask(WindowRequest request)
            {
                List<DesktopWindow> found = new List<DesktopWindow>();
                for (int i = 0; i < _windows.Count; i++)
                {
                    string id = "w" + i;
                    if (request.Type != WindowRequestTypeEnum.LIST && request.WindowId != id)
                        continue;

                    found.Add(new DesktopWindow
                    {
                        Id = id,
                        ProcessId = _windows[i].ProcessId,
                        Title = _windows[i].Title,
                        WindowClass = "firefox",
                        Outside = _windows[i].Place,
                        Inside = _windows[i].Place,
                        Surface = _saysSurface ? _windows[i].Surface : RectangleF.Empty,
                    });
                }

                return found;
            }
        }
    }
}
