using Core.Enums;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The end of a capture.</summary>
    public sealed class SystemStopInputCaptureHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // The settings page stops a capture as it ends and again as it closes, and catches nothing.
        [Fact]
        public async Task Nothing_more_is_heard_and_a_second_stop_is_no_error()
        {
            await _app.DoAsync("System.startInputCapture", InputCaptureEnum.HOTKEY);

            await _app.DoAsync("System.stopInputCapture", InputCaptureEnum.HOTKEY);
            await _app.DoAsync("System.stopInputCapture", InputCaptureEnum.HOTKEY);
            _app.Input.RaiseKey("VcF7");

            _app.Broadcasts.Sent.ShouldBeEmpty();
            _app.Input.Calls.ShouldBe(["listen for mouse", "stop mouse"]);
        }

        [Fact]
        public async Task A_late_stop_does_not_end_the_capture_that_came_after()
        {
            await _app.DoAsync("System.startInputCapture", InputCaptureEnum.HOTKEY);

            await _app.DoAsync("System.stopInputCapture", InputCaptureEnum.OVERLAY);
            _app.Input.RaiseKey("VcF7");

            _app.Broadcasts.Sent.ShouldHaveSingleItem();
        }
    }
}
