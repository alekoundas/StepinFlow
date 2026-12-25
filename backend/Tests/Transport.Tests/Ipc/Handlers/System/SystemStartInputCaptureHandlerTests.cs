using Core.Enums;
using Core.Models.Business;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The overlay, Pick a point and a hotkey's field, which hear the next presses.</summary>
    public sealed class SystemStartInputCaptureHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // Each has a message of its own, so a late press is not taken by what opened after it.
        [Theory]
        [InlineData(InputCaptureEnum.OVERLAY, BroadcastTypeEnum.OVERLAY_MOUSE_EVENT)]
        [InlineData(InputCaptureEnum.POINT, BroadcastTypeEnum.POINT_CAPTURE_EVENT)]
        [InlineData(InputCaptureEnum.HOTKEY, BroadcastTypeEnum.HOTKEY_CAPTURE_EVENT)]
        public async Task What_is_pressed_is_sent_to_what_asked_for_it(InputCaptureEnum capture, BroadcastTypeEnum message)
        {
            await _app.DoAsync("System.startInputCapture", capture);

            _app.Input.RaiseKey("VcF7");

            (BroadcastTypeEnum type, object? payload) = _app.Broadcasts.Sent.ShouldHaveSingleItem();
            (type, payload.ShouldBeOfType<RecordedInput>().KeyChar).ShouldBe((message, "VcF7"));
        }

        [Theory]
        [InlineData(InputCaptureEnum.OVERLAY)]
        [InlineData(InputCaptureEnum.POINT)]
        public async Task A_place_on_the_screen_is_refused_while_desktop_control_is_off(InputCaptureEnum capture)
        {
            _app.Permissions.DesktopState = PermissionStateEnum.NOT_GRANTED;

            (await _app.RefusedAsync("System.startInputCapture", capture)).ShouldBe("Desktop control is off, so StepinFlow cannot see the screen. Allow it from Home.");
            _app.Input.Calls.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_hotkey_needs_no_desktop_control()
        {
            _app.Permissions.DesktopState = PermissionStateEnum.NOT_GRANTED;

            await _app.DoAsync("System.startInputCapture", InputCaptureEnum.HOTKEY);
        }

        [Theory]
        [InlineData(InputCaptureEnum.OVERLAY)]
        [InlineData(InputCaptureEnum.POINT)]
        [InlineData(InputCaptureEnum.HOTKEY)]
        public async Task Every_capture_is_refused_while_input_monitoring_is_off(InputCaptureEnum capture)
        {
            _app.Permissions.InputState = PermissionStateEnum.NOT_GRANTED;

            (await _app.RefusedAsync("System.startInputCapture", capture)).ShouldBe("Input monitoring is off, so StepinFlow cannot hear the keyboard and mouse. Allow it from Home.");
            _app.Input.Calls.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_second_capture_waits_for_the_first_to_close()
        {
            await _app.DoAsync("System.startInputCapture", InputCaptureEnum.OVERLAY);

            (await _app.RefusedAsync("System.startInputCapture", InputCaptureEnum.HOTKEY)).ShouldBe("Input is being captured for something else. Close it and start again.");
        }
    }
}
