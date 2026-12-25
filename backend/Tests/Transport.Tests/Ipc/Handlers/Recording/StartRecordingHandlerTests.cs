using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The recording bar's Start.</summary>
    public sealed class StartRecordingHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;

        public StartRecordingHandlerTests()
        {
            _recording = new TestRecording(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_listens_from_then_on_and_every_window_is_told()
        {
            int flowId = await _recording.SetUpAsync();

            await _recording.StartAsync(flowId);

            _app.Input.Calls.ShouldBe(["listen for text", "listen for mouse", "hold back 2"]);
            _app.Broadcasts.Sent.ShouldContain(x => x.Payload is RecordingProgressDto && ((RecordingProgressDto)x.Payload).State == RecordingStateEnum.RECORDING);
        }

        // Only Linux has the browser tabs' switch.
        [Fact]
        public async Task A_permission_that_is_off_is_named_and_nothing_is_listened_to()
        {
            int flowId = await _recording.SetUpAsync();
            RecordingStartDto start = new RecordingStartDto { FlowId = flowId, ElectronProcessId = 42 };

            _app.Permissions.BrowserTabsState = PermissionStateEnum.NOT_GRANTED;
            (await _app.RefusedAsync("Recording.start", start)).ShouldBe("Browser tabs are off, so StepinFlow cannot read a browser's tabs. Allow them from Home.");
            _app.Permissions.InputState = PermissionStateEnum.NOT_GRANTED;
            (await _app.RefusedAsync("Recording.start", start)).ShouldBe("Input monitoring is off, so StepinFlow cannot hear the keyboard and mouse. Allow it from Home.");
            _app.Permissions.DesktopState = PermissionStateEnum.WAITING;
            (await _app.RefusedAsync("Recording.start", start)).ShouldBe("Desktop control is off, so StepinFlow cannot see the screen. Allow it from Home.");

            _app.Input.Calls.ShouldBeEmpty();
        }

        [Fact]
        public async Task One_at_a_time_and_only_for_a_flow_with_a_main_window()
        {
            int without = _app.Database.SaveFlow(new Flow { Name = "Without" });
            (await _app.RefusedAsync("Recording.start", new RecordingStartDto { FlowId = without, ElectronProcessId = 42 })).ShouldBe("Pick the window the flow works in before recording.");

            int flowId = await _recording.SetUpAsync();
            await _recording.StartAsync(flowId);
            (await _app.RefusedAsync("Recording.start", new RecordingStartDto { FlowId = flowId, ElectronProcessId = 42 })).ShouldBe("A recording is already running.");
        }
    }
}
