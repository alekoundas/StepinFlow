using System.Drawing;
using Core.Enums;
using Core.Paths;
using Microsoft.Extensions.Time.Testing;
using Platform.Linux.Input;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Tests.RemoteDesktop;
using Platform.Linux.Tests.Screen;
using Tests.Shared;

namespace Platform.Linux.Tests.Input
{
    /// <summary>A flow's moves, clicks and scrolls as they reach the desktop, and where it finds the pointer.</summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class MousePlatformTests : IDisposable
    {
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        private readonly TestEnvironment _environment = new TestEnvironment();
        private readonly FakeTimeProvider _time = new FakeTimeProvider();

        public MousePlatformTests()
        {
            _environment.SetDesktop("wayland", "KDE");
        }

        public void Dispose()
        {
            _environment.Dispose();
        }

        // The one on the right is at 200%, so everything starts at twice its place in the desktop's own space.
        [Theory]
        [InlineData("KDE", 20, 10)]
        [InlineData("GNOME", 40, 20)]
        public async Task A_move_goes_to_the_monitor_with_that_point_as_the_desktop_counts(string named, int x, int y)
        {
            _environment.SetDesktop("wayland", named);
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48), TestPicture.Colours(100, 60));
            FakeMonitor right = desktop.Monitors[1];
            right.Size = new Size(50, 30);
            using RemoteDesktopSession session = await desktop.OpenAsync();
            MousePlatform mouse = new MousePlatform(session, _time);

            mouse.MoveCursor(128 + 40, 20).ShouldBeNull();

            PressesOn(desktop, session).ShouldBe([$"NotifyPointerMotionAbsolute {right.NodeId} {x} {y}"]);
        }

        [Fact]
        public async Task A_point_on_no_shared_monitor_is_told_and_nothing_moves()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            MousePlatform mouse = new MousePlatform(session, _time);

            mouse.MoveCursor(64, 10).ShouldBe("The cursor could not go to 64, 10: no shared monitor has that point.");

            PressesOn(desktop, session).ShouldBeEmpty();
        }

        // What the desktop says lags a picture or two behind a move.
        [Fact]
        public async Task Right_after_a_move_the_pointer_is_where_it_went_and_then_where_the_desktop_says()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            MousePlatform mouse = new MousePlatform(session, _time);
            desktop.Monitors[0].MovePointer(new Point(5, 6));
            SpinWait.SpinUntil(() => session.Streams().SeenPointer() == new Point(5, 6), LONG_ENOUGH).ShouldBeTrue();
            mouse.CursorPosition().ShouldBe(new Point(5, 6));

            mouse.MoveCursor(30, 20);
            mouse.CursorPosition().ShouldBe(new Point(30, 20));

            _time.Advance(TimeSpan.FromMilliseconds(299));
            mouse.CursorPosition().ShouldBe(new Point(30, 20));

            _time.Advance(TimeSpan.FromMilliseconds(1));
            mouse.CursorPosition().ShouldBe(new Point(5, 6));
        }

        [Fact]
        public async Task Where_no_monitor_shows_it_the_last_move_counts_and_before_one_nobody_knows()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            MousePlatform mouse = new MousePlatform(session, _time);

            Should.Throw<InvalidOperationException>(() => mouse.CursorPosition()).Message.ShouldStartWith("Where the pointer is is not known");

            mouse.MoveCursor(30, 20);
            _time.Advance(TimeSpan.FromMinutes(1));
            mouse.CursorPosition().ShouldBe(new Point(30, 20));
        }

        [Theory]
        [InlineData(CursorButtonTypeEnum.LEFT_BUTTON, 272)]
        [InlineData(CursorButtonTypeEnum.RIGHT_BUTTON, 273)]
        [InlineData(CursorButtonTypeEnum.MIDDLE_BUTTON, 274)]
        public async Task A_button_goes_down_and_up(CursorButtonTypeEnum button, int code)
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            MousePlatform mouse = new MousePlatform(session, _time);

            mouse.ButtonDown(button);
            mouse.ButtonUp(button);

            PressesOn(desktop, session).ShouldBe([$"NotifyPointerButton {code} 1", $"NotifyPointerButton {code} 0"]);
        }

        // The wheel that goes up and down is 0, the one that goes sideways 1.
        [Theory]
        [InlineData(CursorScrollDirectionTypeEnum.UP, "0 -1")]
        [InlineData(CursorScrollDirectionTypeEnum.DOWN, "0 1")]
        [InlineData(CursorScrollDirectionTypeEnum.LEFT, "1 -1")]
        [InlineData(CursorScrollDirectionTypeEnum.RIGHT, "1 1")]
        public async Task A_notch_turns_the_wheel_one_step(CursorScrollDirectionTypeEnum direction, string expected)
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            MousePlatform mouse = new MousePlatform(session, _time);

            mouse.ScrollNotch(direction);

            PressesOn(desktop, session).ShouldBe([$"NotifyPointerAxisDiscrete {expected}"]);
        }

        [Theory]
        [InlineData("", 3)]
        [InlineData("[KDE]\nWheelScrollLines=7\n", 7)]
        public void A_notch_is_three_lines_unless_the_desktop_has_it_otherwise(string settings, uint lines)
        {
            string config = Directory.CreateTempSubdirectory("sflw-config-").FullName;
            _environment.Set("XDG_CONFIG_HOME", config);
            File.WriteAllText(Path.Combine(config, "kdeglobals"), settings);
            using RemoteDesktopSession session = new RemoteDesktopSession(new DesktopPermissionToken(new PathService(config)), _time);
            MousePlatform mouse = new MousePlatform(session, _time);

            mouse.ScrollPerNotch(isHorizontal: false).ShouldBe(lines);
            mouse.ScrollPerNotch(isHorizontal: true).ShouldBe(lines);

            Directory.Delete(config, recursive: true);
        }

        [Fact]
        public async Task Followed_it_is_asked_for_twice_as_often()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            MousePlatform mouse = new MousePlatform(session, _time);

            mouse.StartFollowingCursor();
            SpinWait.SpinUntil(() => desktop.Monitors[0].MaxFps() == 20, LONG_ENOUGH).ShouldBeTrue();

            // Two seconds after, by the session's own clock.
            mouse.StopFollowingCursor();
            SpinWait.SpinUntil(() => desktop.Monitors[0].MaxFps() == 10, LONG_ENOUGH).ShouldBeTrue();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Once it has answered them all.
        private static List<string> PressesOn(AllowedDesktop desktop, RemoteDesktopSession session)
        {
            session.Presses().WaitForAnswers();
            return desktop.Service.Presses();
        }
    }
}
