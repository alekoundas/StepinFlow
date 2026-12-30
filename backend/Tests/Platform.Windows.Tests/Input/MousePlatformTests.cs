using System.Drawing;
using System.Windows.Forms;
using Core.Enums;
using Core.Ports;
using Platform.Windows.Input;
using Platform.Windows.Tests.Desktops;
using SharpHook.Data;

namespace Platform.Windows.Tests.Input
{
    /// <summary>
    /// The buttons and the wheel as SharpHook gets them. A stand-in takes them, so nothing is pressed for real,
    /// and the cursor is only asked where it is, or to move from a desktop it is not on.
    /// </summary>
    public sealed class MousePlatformTests : IDisposable
    {
        private readonly FakeSimulationProvider _provider = new FakeSimulationProvider();
        private readonly MousePlatform _mouse;

        public MousePlatformTests()
        {
            _mouse = new MousePlatform(_provider);
        }

        public void Dispose()
        {
            _mouse.Dispose();
        }

        // Without a position of its own, so nothing moves the cursor.
        [Theory]
        [InlineData(CursorButtonTypeEnum.LEFT_BUTTON, MouseButton.Button1)]
        [InlineData(CursorButtonTypeEnum.RIGHT_BUTTON, MouseButton.Button2)]
        [InlineData(CursorButtonTypeEnum.MIDDLE_BUTTON, MouseButton.Button3)]
        public void A_button_goes_down_and_up_where_the_cursor_is(CursorButtonTypeEnum button, MouseButton pressed)
        {
            _mouse.ButtonDown(button);
            _mouse.ButtonUp(button);

            _provider.Posted.Select(x => (x.Type, x.Mouse.Button)).ShouldBe(
            [
                (EventType.MousePressedIgnoreCoordinates, pressed),
                (EventType.MouseReleasedIgnoreCoordinates, pressed),
            ]);
        }

        [Theory]
        [InlineData(CursorScrollDirectionTypeEnum.UP, 120, MouseWheelScrollDirection.Vertical)]
        [InlineData(CursorScrollDirectionTypeEnum.DOWN, -120, MouseWheelScrollDirection.Vertical)]
        [InlineData(CursorScrollDirectionTypeEnum.LEFT, 120, MouseWheelScrollDirection.Horizontal)]
        [InlineData(CursorScrollDirectionTypeEnum.RIGHT, -120, MouseWheelScrollDirection.Horizontal)]
        public void A_notch_turns_the_wheel_its_way(CursorScrollDirectionTypeEnum direction, int rotation, MouseWheelScrollDirection wheel)
        {
            _mouse.ScrollNotch(direction);

            UioHookEvent posted = _provider.Posted.ShouldHaveSingleItem();
            (posted.Type, (int)posted.Wheel.Rotation, posted.Wheel.Direction).ShouldBe((EventType.MouseWheel, rotation, wheel));
        }

        [Fact]
        public void A_notch_scrolls_as_far_as_the_person_set()
        {
            _mouse.ScrollPerNotch(isHorizontal: false).ShouldBe((uint)SystemInformation.MouseWheelScrollLines);
            _mouse.ScrollPerNotch(isHorizontal: true).ShouldBeGreaterThan(0u);
        }

        // Whoever is at the PC may be moving it, so it is asked until both say the same.
        [Fact]
        public void The_cursor_is_where_Windows_has_it_whether_it_is_followed_or_not()
        {
            SpinWait.SpinUntil(() => _mouse.CursorPosition() == Cursor.Position, 5000).ShouldBeTrue();

            _mouse.StartFollowingCursor();
            SpinWait.SpinUntil(() => _mouse.CursorPosition() == Cursor.Position, 5000).ShouldBeTrue();
            _mouse.StopFollowingCursor();
        }

        // Windows moves it for no one who is not on the desktop it is on, as it moves it for no one while a
        // program executed as administrator is in front.
        [Fact]
        public void A_cursor_that_did_not_move_says_so()
        {
            using HiddenDesktop desktop = new HiddenDesktop();
            IMousePlatform mouse = desktop.Reach<IMousePlatform>(_mouse);
            Point where = _mouse.CursorPosition();

            mouse.MoveCursor(where.X, where.Y).ShouldBe("The cursor did not move. The window in front is probably running as administrator.");
        }
    }
}
