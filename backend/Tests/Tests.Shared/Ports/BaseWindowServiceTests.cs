using System.Drawing;
using Core.Models.Business;
using Core.Ports;
using Shouldly;
using Xunit;

namespace Tests.Shared.Ports
{
    /// <summary>
    /// What Business counts on from the windows of any system. Each system's service passes these on real
    /// windows, and so does the fake that stands in for it.
    /// </summary>
    public abstract class BaseWindowServiceTests
    {
        private static readonly Rectangle PLACE = new Rectangle(100, 80, 700, 500);
        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(10);

        /// <summary>The service, with these windows open, from the back to the front.</summary>
        protected abstract Task<IWindowService> OpenAsync(params TestWindow[] windows);

        /// <summary>False where no window is ever in front.</summary>
        protected virtual bool HasFront
        {
            get { return true; }
        }


        // ================================================================
        // Finding
        // ================================================================

        [Fact]
        public async Task Windows_with_a_title_are_listed_the_front_one_first()
        {
            IWindowService windows = await OpenAsync(
                new TestWindow { Title = "Back" },
                new TestWindow { Title = " " },
                new TestWindow { Title = string.Empty },
                new TestWindow { Title = "Front" });

            IReadOnlyList<SystemWindow> listed = windows.ListWindows();

            listed.Select(x => x.Title).ShouldBe(["Front", "Back"]);
            listed.ShouldAllBe(x => x.ProcessId > 0 && x.ProcessId == windows.GetProcessId(x.Handle) && x.ProcessName.Length > 0);
        }

        [Fact]
        public async Task The_window_at_a_point_is_the_top_one_there()
        {
            IWindowService windows = await OpenAsync(
                new TestWindow { Title = "Under", Place = new Rectangle(100, 100, 600, 400) },
                new TestWindow { Title = "Above", Place = new Rectangle(300, 200, 600, 400) });
            WindowHandle above = HandleOf(windows, "Above");

            TopLevelWindow found = windows.GetWindowAt(new Point(500, 350));

            (found.Handle, found.Title, found.ProcessId).ShouldBe((above, "Above", windows.GetProcessId(above)));
            windows.GetWindowAt(new Point(200, 350)).Title.ShouldBe("Under");
            windows.GetWindowAt(new Point(50, 50)).Handle.ShouldBe(WindowHandle.None);
        }

        [Fact]
        public async Task A_focused_window_is_the_one_in_front()
        {
            Assert.SkipUnless(HasFront, "No window is ever in front here.");
            IWindowService windows = await OpenAsync(new TestWindow { Title = "Back" }, new TestWindow { Title = "Front" });
            WindowHandle back = HandleOf(windows, "Back");

            windows.FocusWindow(back).ShouldBeTrue();

            TopLevelWindow front = windows.GetWindowInFront();
            (front.Handle, front.Title, front.ProcessId).ShouldBe((back, "Back", windows.GetProcessId(back)));
        }


        // ================================================================
        // Measuring and changing
        // ================================================================

        [Fact]
        public async Task A_window_is_measured_whole_or_inside_its_title_bar_and_borders()
        {
            IWindowService windows = await OpenAsync(new TestWindow { Place = PLACE });
            WindowHandle window = HandleOf(windows, "Notes");

            Rectangle inside = windows.GetWindowBounds(window, ignoreWindowBorders: true);

            windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(PLACE);
            PLACE.Contains(inside).ShouldBeTrue();
            inside.Top.ShouldBeGreaterThan(PLACE.Top);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_minimised_window_has_nothing_to_measure(bool isInside)
        {
            IWindowService windows = await OpenAsync(new TestWindow { Place = PLACE, IsMinimised = true });

            windows.GetWindowBounds(HandleOf(windows, "Notes"), isInside).ShouldBe(Rectangle.Empty);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_resize_sets_the_size_it_is_measured_by_and_leaves_the_corner(bool isInside)
        {
            IWindowService windows = await OpenAsync(new TestWindow { Place = PLACE });
            WindowHandle window = HandleOf(windows, "Notes");

            windows.ResizeWindow(window, 900, 450, isInside).ShouldBeTrue();

            windows.GetWindowBounds(window, isInside).Size.ShouldBe(new Size(900, 450));
            windows.GetWindowBounds(window, ignoreWindowBorders: false).Location.ShouldBe(PLACE.Location);
        }

        // It was told, which is all the step asks.
        [Fact]
        public async Task A_window_that_keeps_its_size_was_still_told()
        {
            IWindowService windows = await OpenAsync(new TestWindow { Place = PLACE, IsFixedSize = true });
            WindowHandle window = HandleOf(windows, "Notes");

            windows.ResizeWindow(window, 900, 450, ignoreWindowBorders: false).ShouldBeTrue();

            windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(PLACE);
        }

        [Fact]
        public async Task A_moved_window_has_its_corner_there_and_keeps_its_size()
        {
            IWindowService windows = await OpenAsync(new TestWindow { Place = PLACE });
            WindowHandle window = HandleOf(windows, "Notes");

            windows.MoveWindow(window, 240, 160).ShouldBeTrue();

            windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(new Rectangle(240, 160, PLACE.Width, PLACE.Height));
        }

        [Fact]
        public async Task A_minimised_window_comes_back_to_be_focused()
        {
            IWindowService windows = await OpenAsync(new TestWindow { Place = PLACE, IsMinimised = true });
            WindowHandle window = HandleOf(windows, "Notes");

            windows.FocusWindow(window).ShouldBe(HasFront);

            windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(PLACE);
        }

        [Fact]
        public async Task A_minimised_window_comes_back_to_be_moved()
        {
            IWindowService windows = await OpenAsync(new TestWindow { Place = PLACE, IsMinimised = true });
            WindowHandle window = HandleOf(windows, "Notes");
            windows.IsWindowOpen(window).ShouldBeTrue();

            windows.MoveWindow(window, 240, 160).ShouldBeTrue();

            windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(new Rectangle(240, 160, PLACE.Width, PLACE.Height));
        }

        [Fact]
        public async Task A_minimised_window_comes_back_to_be_resized()
        {
            IWindowService windows = await OpenAsync(new TestWindow { Place = PLACE, IsMinimised = true });
            WindowHandle window = HandleOf(windows, "Notes");

            windows.ResizeWindow(window, 900, 450, ignoreWindowBorders: true).ShouldBeTrue();

            windows.GetWindowBounds(window, ignoreWindowBorders: true).Size.ShouldBe(new Size(900, 450));
        }


        // ================================================================
        // Closing
        // ================================================================

        [Fact]
        public async Task A_closed_window_is_not_there_any_more()
        {
            IWindowService windows = await OpenAsync(new TestWindow());
            WindowHandle window = HandleOf(windows, "Notes");

            windows.CloseWindow(window).ShouldBeTrue();

            SpinWait.SpinUntil(() => windows.GetProcessId(window) == 0, PATIENCE).ShouldBeTrue("The window did not close.");
            windows.ListWindows().ShouldBeEmpty();
            ShouldHaveNothingToAsk(windows, window);
        }

        [Fact]
        public async Task A_window_that_asks_before_closing_took_the_close_and_is_still_there()
        {
            IWindowService windows = await OpenAsync(new TestWindow { AsksBeforeClosing = true });
            WindowHandle window = HandleOf(windows, "Notes");

            windows.CloseWindow(window).ShouldBeTrue();

            SpinWait.SpinUntil(() => !windows.IsWindowOpen(window), TimeSpan.FromMilliseconds(300)).ShouldBeFalse();
        }

        [Fact]
        public async Task No_window_has_nothing_to_ask()
        {
            IWindowService windows = await OpenAsync(new TestWindow());

            ShouldHaveNothingToAsk(windows, WindowHandle.None);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static WindowHandle HandleOf(IWindowService windows, string title)
        {
            return windows.ListWindows().Single(x => x.Title == title).Handle;
        }

        private static void ShouldHaveNothingToAsk(IWindowService windows, WindowHandle window)
        {
            windows.IsWindowOpen(window).ShouldBeFalse();
            windows.GetProcessId(window).ShouldBe(0);
            windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(Rectangle.Empty);
            windows.GetWindowBounds(window, ignoreWindowBorders: true).ShouldBe(Rectangle.Empty);
            windows.FocusWindow(window).ShouldBeFalse();
            windows.ResizeWindow(window, 900, 450, ignoreWindowBorders: true).ShouldBeFalse();
            windows.ResizeWindow(window, 900, 450, ignoreWindowBorders: false).ShouldBeFalse();
            windows.MoveWindow(window, 240, 160).ShouldBeFalse();
            windows.CloseWindow(window).ShouldBeFalse();
        }
    }
}
