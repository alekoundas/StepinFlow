using Core.Enums;
using Platform.Windows.Input;
using SharpHook.Data;

namespace Platform.Windows.Tests.Input
{
    /// <summary>The buttons and the wheel as SharpHook gets them. A stand-in takes them, so nothing is pressed for real.</summary>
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
        [Fact]
        public void A_button_goes_down_and_up_where_the_cursor_is()
        {
            _mouse.ButtonDown(CursorButtonTypeEnum.RIGHT_BUTTON);
            _mouse.ButtonUp(CursorButtonTypeEnum.RIGHT_BUTTON);

            _provider.Posted.Select(x => (x.Type, x.Mouse.Button)).ShouldBe(
            [
                (EventType.MousePressedIgnoreCoordinates, MouseButton.Button2),
                (EventType.MouseReleasedIgnoreCoordinates, MouseButton.Button2),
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
    }
}
