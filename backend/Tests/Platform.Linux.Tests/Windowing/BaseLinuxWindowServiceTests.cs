using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Core.Ports;
using Platform.Linux.Models;
using Platform.Linux.Processes;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Windowing;
using Platform.Linux.Windowing.Enums;
using System.Drawing;
using Tests.Shared.Ports;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.Windowing
{
    /// <summary>
    /// Other programs' windows, through a desktop's real script on the test's windows. One monitor at
    /// 100% with one at 200% on its right, but where a test says otherwise. Each desktop executes all of
    /// these and those of every system, and has a few of its own.
    /// </summary>
    public abstract class BaseLinuxWindowServiceTests : BaseWindowServiceTests, IAsyncDisposable
    {
        protected static readonly WindowQuery FIRESTONE = new WindowQuery { ProcessName = "Firestone" };

        private protected static readonly List<SharedMonitor> MONITORS =
        [
            new SharedMonitor { DeviceId = "DP-1", IsPrimary = true, LogicalBounds = new Rectangle(0, 0, 1920, 1080), Bounds = new Rectangle(0, 0, 1920, 1080) },
            new SharedMonitor { DeviceId = "eDP-1", LogicalBounds = new Rectangle(1920, 0, 1280, 720), Bounds = new Rectangle(1920, 0, 2560, 1440) },
        ];

        // Laid out as /proc is.
        private readonly string _processes = Directory.CreateTempSubdirectory("sflw-proc-").FullName;

        private StartedDesktop? _opened;

        public virtual async ValueTask DisposeAsync()
        {
            if (_opened != null)
                await _opened.DisposeAsync();

            Directory.Delete(_processes, recursive: true);
            GC.SuppressFinalize(this);
        }


        // ================================================================
        // The desktop
        // ================================================================

        /// <summary>Its window manager on the test's bus, with the test's windows.</summary>
        protected abstract Task<IDisposable> StartWindowManagerAsync(string busAddress, FakeDesktop desktop);

        /// <summary>StepinFlow's script there, which nothing has asked yet.</summary>
        private protected abstract IWindowScript ScriptOn(string busAddress);

        // On the monitor at 100%, where the desktop's own pixels are the screen's.
        protected override async Task<IWindowService> OpenAsync(params TestWindow[] windows)
        {
            _opened = await StartAsync(windows.Select(x => new FakeWindow
            {
                Title = x.Title,
                X = x.Place.X,
                Y = x.Place.Y,
                Width = x.Place.Width,
                Height = x.Place.Height,
                IsMinimized = x.IsMinimised,
                IsFixedSize = x.IsFixedSize,
                AsksBeforeClosing = x.AsksBeforeClosing,
            }).ToArray());

            return _opened.Windows;
        }

        private protected Task<StartedDesktop> StartAsync(params FakeWindow[] windows)
        {
            return StartAsync(new FakeDesktop { Windows = windows.ToList() }, MONITORS);
        }

        // No monitors is desktop control being off.
        private protected async Task<StartedDesktop> StartAsync(FakeDesktop desktop, List<SharedMonitor>? monitors)
        {
            TestBus bus = await TestBus.StartAsync();
            IDisposable windowManager = await StartWindowManagerAsync(bus.Address, desktop);
            CountedScript script = new CountedScript(ScriptOn(bus.Address));

            return new StartedDesktop(bus, windowManager, script, ServiceOver(script, monitors));
        }

        private protected WindowService ServiceOver(IWindowScript script, List<SharedMonitor>? monitors)
        {
            return new WindowService(script, new ProcessTable(_processes), () => monitors ?? throw new InvalidOperationException("Desktop control is off."), TimeProvider.System);
        }


        // ================================================================
        // Finding
        // ================================================================

        // The last one's process cannot be read here.
        [Theory]
        [InlineData(41, "Firestone.x86_64", "Firestone.x86_64")]
        [InlineData(41, "Firestone.exe", "steam_app_1013320")]
        [InlineData(0, "", "Firestone.x86_64")]
        public async Task A_window_is_found_by_its_program_whatever_its_ending(int processId, string process, string windowClass)
        {
            AddProcess(processId, process);
            AddProcess(42, "dolphin");

            await using StartedDesktop desktop = await StartAsync(
                new FakeWindow { ProcessId = processId, WindowClass = windowClass },
                new FakeWindow { ProcessId = 42, WindowClass = "org.kde.dolphin", Title = "Firestone - Dolphin" });

            SystemWindow window = desktop.Windows.ListWindows().Where(x => WindowNameMatchHelper.Matches(x, FIRESTONE)).ShouldHaveSingleItem();
            window.Title.ShouldBe("Firestone");
            window.ProcessName.ShouldBe("Firestone");
        }

        // As from inside a Flatpak, which counts its processes from 1: here the number is another
        // program's.
        [Fact]
        public async Task A_window_whose_process_has_another_name_is_found_by_its_class()
        {
            AddProcess(41, "dbus-broker");

            await using StartedDesktop desktop = await StartAsync(new FakeWindow());

            desktop.FindWindow(FIRESTONE).IsValid.ShouldBeTrue();
            desktop.FindWindow(new WindowQuery { ProcessName = "dolphin" }).IsValid.ShouldBeFalse();
        }

        [Fact]
        public async Task A_title_narrows_it_further()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { Title = "Ψάρι é 🐟 - Settings" }, new FakeWindow { Title = "Firestone" });

            WindowQuery query = new WindowQuery { ProcessName = "Firestone", TitlePattern = "Ψάρι é 🐟", TitleMatchMode = TitleMatchModeEnum.STARTS_WITH };

            desktop.Windows.ListWindows().Where(x => WindowNameMatchHelper.Matches(x, query)).ShouldHaveSingleItem().Title.ShouldBe("Ψάρι é 🐟 - Settings");
        }

        // A window manager lists from the back, its own windows and the desktop's included.
        [Fact]
        public async Task Only_open_application_windows_are_listed_the_front_one_first_and_minimised_ones_last()
        {
            await using StartedDesktop desktop = await StartAsync(
                new FakeWindow { Title = "Desktop", Kind = "panel" },
                new FakeWindow { Title = "Back" },
                new FakeWindow { Title = " " },
                new FakeWindow { Title = string.Empty },
                new FakeWindow { Title = "Minimised", IsMinimized = true },
                new FakeWindow { Title = "Front" },
                new FakeWindow { Title = "Closed", HasClosed = true },
                new FakeWindow { Title = "Menu", Kind = "menu" },
                new FakeWindow { Title = "Outline", Kind = "unmanaged" });

            desktop.Windows.ListWindows().Select(x => x.Title).ShouldBe(["Front", "Back", "Minimised"]);
        }

        [Fact]
        public async Task A_window_is_found_by_the_pixels_of_a_monitor_at_twice_its_size()
        {
            await using StartedDesktop desktop = await StartAsync(
                new FakeWindow { Title = "Under", ProcessId = 7, X = 1920, Y = 0, Width = 1280, Height = 720 },
                new FakeWindow { Title = "Above", ProcessId = 8, X = 2420, Y = 200, Width = 300, Height = 300 },
                new FakeWindow { Title = "Menu", Kind = "menu", X = 1940, Y = 20, Width = 100, Height = 100 },
                new FakeWindow { Title = "Minimised", X = 1920, Y = 0, Width = 1280, Height = 720, IsMinimized = true });

            // At 200%, 2420 is 1000 pixels into the second monitor.
            TopLevelWindow above = desktop.Windows.GetWindowAt(new Point(2920, 400));
            above.Title.ShouldBe("Above");
            above.ProcessId.ShouldBe(8);
            above.Handle.ShouldBe(desktop.WindowTitled("Above"));

            // Its last pixel, and the first past each edge.
            desktop.Windows.GetWindowAt(new Point(3519, 999)).Title.ShouldBe("Above");
            desktop.Windows.GetWindowAt(new Point(2919, 400)).Title.ShouldBe("Under");
            desktop.Windows.GetWindowAt(new Point(2920, 399)).Title.ShouldBe("Under");
            desktop.Windows.GetWindowAt(new Point(3520, 999)).Title.ShouldBe("Under");
            desktop.Windows.GetWindowAt(new Point(3519, 1000)).Title.ShouldBe("Under");

            desktop.Windows.GetWindowAt(new Point(1960, 40)).Title.ShouldBe("Menu");
            desktop.Windows.GetWindowAt(new Point(10, 10)).Handle.ShouldBe(WindowHandle.None);
        }

        [Fact]
        public async Task The_window_in_front_is_the_one_with_the_keys()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { Title = "Keys", IsInFront = true }, new FakeWindow { Title = "Above" });

            desktop.Windows.GetWindowInFront().Title.ShouldBe("Keys");
            desktop.Windows.GetWindowInFront().Handle.ShouldBe(desktop.WindowTitled("Keys"));
        }

        [Fact]
        public async Task With_no_window_in_front_there_is_none()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow());

            desktop.Windows.GetWindowInFront().Handle.ShouldBe(WindowHandle.None);
        }


        // ================================================================
        // Measuring
        // ================================================================

        [Theory]
        [InlineData(100, 80, false, 100, 80, 1280, 750)]
        [InlineData(100, 80, true, 102, 110, 1276, 718)]
        [InlineData(1940, 50, false, 1960, 100, 2560, 1500)]
        [InlineData(1940, 50, true, 1964, 160, 2552, 1436)]
        public async Task A_window_is_measured_in_physical_pixels(int x, int y, bool isInside, int left, int top, int width, int height)
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { X = x, Y = y });

            desktop.Windows.GetWindowBounds(desktop.FindWindow(FIRESTONE), isInside).ShouldBe(new Rectangle(left, top, width, height));
        }

        [Fact]
        public async Task A_shadow_the_program_draws_is_known_and_is_no_part_of_the_window()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { TitleBar = 0, Border = 0, Shadow = 23 });

            DesktopWindow window = desktop.Windows.WindowAt(new Point(200, 200)).ShouldNotBeNull();
            window.Inside.ShouldBe(new RectangleF(100, 80, 1280, 750));
            window.Surface.ShouldBe(new RectangleF(77, 57, 1326, 796));
        }

        // The recording asks inside the input hook, which an exception would end.
        [Fact]
        public async Task Without_desktop_control_windows_are_found_and_not_measured()
        {
            AddProcess(41, "Firestone.x86_64");
            await using StartedDesktop desktop = await StartAsync(new FakeDesktop { Windows = [new FakeWindow { IsInFront = true }] }, null);

            WindowHandle window = desktop.FindWindow(FIRESTONE);
            window.IsValid.ShouldBeTrue();
            desktop.Windows.GetProcessId(window).ShouldBe(41);
            desktop.Windows.FocusWindow(window).ShouldBeTrue();
            desktop.Windows.GetWindowInFront().Title.ShouldBe("Firestone");

            Should.Throw<InvalidOperationException>(() => desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: false)).Message.ShouldBe("Desktop control is off.");
            desktop.Windows.GetWindowAt(new Point(200, 200)).Handle.ShouldBe(WindowHandle.None);
        }

        [Fact]
        public async Task Without_the_window_manager_only_the_input_hooks_questions_stay_quiet()
        {
            await using TestBus bus = await TestBus.StartAsync();
            WindowService windows = ServiceOver(ScriptOn(bus.Address), MONITORS);

            windows.GetWindowAt(new Point(200, 200)).Handle.ShouldBe(WindowHandle.None);
            windows.GetWindowInFront().Handle.ShouldBe(WindowHandle.None);
            Should.Throw<InvalidOperationException>(() => windows.ListWindows());
        }


        // ================================================================
        // Changing
        // ================================================================

        [Fact]
        public async Task A_window_whose_dialog_takes_the_keys_is_in_front()
        {
            FakeWindow main = new FakeWindow();
            await using StartedDesktop desktop = await StartAsync(main, new FakeWindow { Title = "Save?", DialogOf = main.Id }, new FakeWindow { Title = "Other", IsInFront = true });

            desktop.Windows.FocusWindow(desktop.WindowTitled("Firestone")).ShouldBeTrue();

            desktop.Windows.GetWindowInFront().Title.ShouldBe("Save?");
        }

        [Fact]
        public async Task A_window_that_takes_no_keys_does_not_come_to_the_front()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { TakesKeys = false });

            desktop.Windows.FocusWindow(desktop.FindWindow(FIRESTONE)).ShouldBeFalse();
        }

        // Each place a window can be in, for an X11 program and for a Wayland one, which takes its
        // time. What filled the screen goes back to where it was first.
        [Theory]
        [InlineData("as it is", 0)]
        [InlineData("as it is", 80)]
        [InlineData("minimised", 0)]
        [InlineData("full screen", 0)]
        [InlineData("full screen", 80)]
        [InlineData("full screen, and maximised under it", 0)]
        [InlineData("maximised", 0)]
        [InlineData("maximised", 80)]
        [InlineData("in a tile", 0)]
        [InlineData("in a tile", 80)]
        public async Task A_resize_sets_the_inside_and_leaves_the_corner(string state, int drawsAfterMs)
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow
            {
                DrawsAfterMs = drawsAfterMs,
                IsMinimized = state == "minimised",
                IsFullScreen = state.StartsWith("full screen", StringComparison.Ordinal),
                IsMaximized = state == "maximised" || state == "full screen, and maximised under it",
                IsTiled = state == "in a tile",
            });

            WindowHandle window = desktop.FindWindow(FIRESTONE);
            desktop.Windows.ResizeWindow(window, 1753, 909, ignoreWindowBorders: true).ShouldBeTrue();

            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: true).ShouldBe(new Rectangle(102, 110, 1753, 909));
            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(new Rectangle(100, 80, 1757, 941));
        }

        [Fact]
        public async Task A_window_still_on_its_way_back_is_waited_for()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { IsMaximized = true, DrawsAfterMs = 80, ComesBackInSteps = true });

            WindowHandle window = desktop.FindWindow(FIRESTONE);
            desktop.Windows.ResizeWindow(window, 1753, 909, ignoreWindowBorders: true).ShouldBeTrue();

            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: true).ShouldBe(new Rectangle(102, 110, 1753, 909));
        }

        [Fact]
        public async Task A_size_is_in_physical_pixels_of_the_monitor_the_window_is_on()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { X = 2000, Y = 50, Width = 800, Height = 500 });

            WindowHandle window = desktop.FindWindow(FIRESTONE);
            desktop.Windows.ResizeWindow(window, 1600, 900, ignoreWindowBorders: true).ShouldBeTrue();

            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: true).ShouldBe(new Rectangle(2084, 160, 1600, 900));
        }

        [Fact]
        public async Task A_title_bar_that_changes_with_the_size_is_measured_again()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { TitleBarOnceResized = 50 });

            WindowHandle window = desktop.FindWindow(FIRESTONE);
            desktop.Windows.ResizeWindow(window, 1000, 600, ignoreWindowBorders: true).ShouldBeTrue();

            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: true).ShouldBe(new Rectangle(102, 130, 1000, 600));
        }

        [Fact]
        public async Task A_window_whose_program_ends_as_it_is_resized_was_not_resized()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { EndsWhenResized = true });

            WindowHandle window = desktop.FindWindow(FIRESTONE);

            desktop.Windows.ResizeWindow(window, 1000, 600, ignoreWindowBorders: true).ShouldBeFalse();
            desktop.Windows.IsWindowOpen(window).ShouldBeFalse();
        }

        [Theory]
        [InlineData(true, 40, 60, 1280, 750)]
        [InlineData(false, 2120, 100, 2560, 1500)]
        public async Task A_window_is_moved_out_of_full_size_and_to_a_monitor_at_twice_its_size(bool isMaximized, int x, int y, int width, int height)
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { IsMaximized = isMaximized });

            WindowHandle window = desktop.FindWindow(FIRESTONE);
            desktop.Windows.MoveWindow(window, x, y).ShouldBeTrue();

            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(new Rectangle(x, y, width, height));
        }

        // It is looked at every 20 ms until it has kept its place for 200, and for a whole second only where it keeps moving.
        [Fact]
        public async Task A_window_that_is_back_at_once_is_not_waited_for_long()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { IsMaximized = true });

            desktop.Windows.MoveWindow(desktop.FindWindow(FIRESTONE), 40, 60).ShouldBeTrue();

            desktop.Script.TimesAsked(WindowRequestTypeEnum.FIND).ShouldBeLessThan(15);
        }

        [Fact]
        public async Task A_window_without_a_close_button_does_not_take_the_close()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { IsCloseable = false });

            WindowHandle window = desktop.FindWindow(FIRESTONE);
            desktop.Windows.CloseWindow(window).ShouldBeFalse();

            await Task.Delay(100, Ct);
            desktop.Windows.IsWindowOpen(window).ShouldBeTrue();
        }

        [Fact]
        public async Task A_handle_that_was_never_a_windows_is_not_open()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow());

            desktop.Windows.IsWindowOpen(new WindowHandle(99)).ShouldBeFalse();
            desktop.Windows.FocusWindow(new WindowHandle(99)).ShouldBeFalse();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void AddProcess(int id, string program)
        {
            if (program.Length == 0)
                return;

            string folder = Directory.CreateDirectory(Path.Combine(_processes, id.ToString(System.Globalization.CultureInfo.InvariantCulture))).FullName;
            File.WriteAllText(Path.Combine(folder, "stat"), $"{id} ({program[..Math.Min(program.Length, 15)]}) S 1 1 1 0 -1");
            File.WriteAllText(Path.Combine(folder, "cmdline"), $"/games/{program}\0");
        }
    }
}
