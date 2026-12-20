using Core.Models.Business;
using Platform.Linux.Accessibility;
using Platform.Linux.Enums;
using Platform.Linux.Models;
using Platform.Linux.SystemActions;
using Platform.Linux.Windowing;
using System.Drawing;

namespace Platform.Linux.Tests.Accessibility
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

        private static readonly WindowQuery FIREFOX = new WindowQuery { ProcessName = "firefox" };


        // ================================================================
        // Reading
        // ================================================================

        [Fact]
        public async Task The_address_is_the_windows_own_address_bar_and_never_a_field_in_a_page()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"] },
                new FakeBrowserWindow { Titles = ["Wikipedia"], Addresses = ["www.wikipedia.org"] });
            LinuxWindowService windows = WindowsOf(accessibility);
            using BrowserTabService tabs = new BrowserTabService(windows, accessibility.BusAddress);

            IReadOnlyList<WindowHandle> found = windows.FindWindows(FIREFOX);

            tabs.FrontAddress(found[0]).ShouldBe("example.org");
            tabs.FrontAddress(found[1]).ShouldBe("www.wikipedia.org");
        }

        [Fact]
        public async Task The_tabs_are_counted_in_strip_order_and_the_front_one_is_known()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["One", "Two", "Three"], Addresses = ["one.org", "two.org", "three.org"], Front = 1 });
            LinuxWindowService windows = WindowsOf(accessibility);
            using BrowserTabService tabs = new BrowserTabService(windows, accessibility.BusAddress);

            WindowHandle window = windows.FindWindow(FIREFOX);

            tabs.TabCount(window).ShouldBe(3);
            tabs.FrontTab(window).ShouldBe(1);
        }

        // A Flatpak's program reaches the accessibility bus through a go-between of another process.
        [Fact]
        public async Task A_Flatpak_browser_is_found_by_its_windows_title()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"], ProcessId = Environment.ProcessId + 1 });
            LinuxWindowService windows = WindowsOf(accessibility);
            using BrowserTabService tabs = new BrowserTabService(windows, accessibility.BusAddress);

            tabs.FrontAddress(windows.FindWindow(FIREFOX)).ShouldBe("example.org");
        }


        // ================================================================
        // Bringing a tab to the front
        // ================================================================

        [Fact]
        public async Task A_tab_is_chosen_by_its_strip_at_its_place_among_the_strips_children()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["One", "Two", "Three"], Addresses = ["one.org", "two.org", "three.org"] });
            LinuxWindowService windows = WindowsOf(accessibility);
            using BrowserTabService tabs = new BrowserTabService(windows, accessibility.BusAddress);

            WindowHandle window = windows.FindWindow(FIREFOX);
            tabs.SelectTab(window, 2).ShouldBeTrue();

            accessibility.Asked.ShouldBe(["SelectChild w0/tabs 3"]);
            tabs.FrontTab(window).ShouldBe(2);
            tabs.FrontAddress(window).ShouldBe("three.org");
        }

        [Fact]
        public async Task A_tab_is_pressed_where_its_strip_cannot_choose()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["One", "Two"], Addresses = ["one.org", "two.org"], CanSelect = false });
            LinuxWindowService windows = WindowsOf(accessibility);
            using BrowserTabService tabs = new BrowserTabService(windows, accessibility.BusAddress);

            WindowHandle window = windows.FindWindow(FIREFOX);
            tabs.SelectTab(window, 1).ShouldBeTrue();

            accessibility.Asked.ShouldBe(["DoAction w0/tab/1"]);
            tabs.FrontAddress(window).ShouldBe("two.org");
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
            LinuxWindowService windows = WindowsOf(accessibility);
            using BrowserTabService tabs = new BrowserTabService(windows, accessibility.BusAddress);

            tabs.PageBounds(windows.FindWindow(FIREFOX)).ShouldBe(new Rectangle(100, 105, 1280, 915));
        }

        [Fact]
        public async Task On_a_monitor_at_twice_its_size_the_page_is_in_its_physical_pixels()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync(
                new FakeBrowserWindow { Titles = ["Example Domain"], Addresses = ["example.org"], Place = new RectangleF(2000, 100, 1000, 600) });
            LinuxWindowService windows = WindowsOf(accessibility);
            using BrowserTabService tabs = new BrowserTabService(windows, accessibility.BusAddress);

            tabs.PageBounds(windows.FindWindow(FIREFOX)).ShouldBe(new Rectangle(2080, 370, 2000, 1030));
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
            LinuxWindowService windows = WindowsOf(accessibility);
            using BrowserTabService tabs = new BrowserTabService(windows, accessibility.BusAddress);

            WindowHandle window = windows.FindWindow(FIREFOX);

            tabs.FrontAddress(window).ShouldBeNull();
            tabs.TabCount(window).ShouldBe(0);
            tabs.FrontTab(window).ShouldBe(-1);
            tabs.SelectTab(window, 0).ShouldBeFalse();
            tabs.PageBounds(window).ShouldBe(Rectangle.Empty);
            accessibility.IsOn.ShouldBeFalse();

            accessibility.IsOn = true;
            accessibility.IsBrowserOnBus = true;
            tabs.FrontAddress(window).ShouldBe("example.org");
            accessibility.TimesTurnedOn.ShouldBe(0);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static LinuxWindowService WindowsOf(FakeAccessibility accessibility)
        {
            return new LinuxWindowService(new BrowserWindowScript(accessibility.Windows), new ProcessTable(NO_PROCESSES), () => MONITORS, TimeProvider.System);
        }


        // ================================================================
        // Private types
        // ================================================================

        // The window manager's side: the fake's windows, each titled by its front tab.
        private sealed class BrowserWindowScript : IWindowScript
        {
            private readonly List<FakeBrowserWindow> _windows;

            public BrowserWindowScript(List<FakeBrowserWindow> windows)
            {
                _windows = windows;
            }

            public List<LinuxWindow> Ask(WindowRequest request)
            {
                List<LinuxWindow> found = new List<LinuxWindow>();
                for (int i = 0; i < _windows.Count; i++)
                {
                    string id = "w" + i;
                    if (request.Type != WindowRequestTypeEnum.LIST && request.WindowId != id)
                        continue;

                    found.Add(new LinuxWindow
                    {
                        Id = id,
                        ProcessId = _windows[i].ProcessId,
                        Title = _windows[i].Title,
                        WindowClass = "firefox",
                        Outside = _windows[i].Place,
                        Inside = _windows[i].Place,
                    });
                }

                return found;
            }
        }
    }
}
