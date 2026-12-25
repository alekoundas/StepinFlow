using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Leaving the recording: what was recorded goes, and the flow made for it.</summary>
    public sealed class DiscardRecordingHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;

        public DiscardRecordingHandlerTests()
        {
            _recording = new TestRecording(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task<int> FlowCountAsync()
        {
            return (await _app.CallAsync<LazyResponseDto<FlowDto>>("Flow.getLazy", new LazyRequestDto())).Data.Count;
        }

        [Fact]
        public async Task The_recording_and_the_flow_the_setup_made_are_gone()
        {
            int flowId = await _recording.SetUpAsync();
            await _recording.RecordAsync(flowId);

            (await _app.CallAsync<bool>("Recording.discard", new RecordingDiscardDto { FlowId = flowId })).ShouldBeTrue();

            (await _app.RefusedAsync("Recording.getResult")).ShouldBe("The recording is not ready yet.");
            (await FlowCountAsync()).ShouldBe(0);
        }

        // Written into already, or one the recording was only to go into.
        [Fact]
        public async Task A_flow_with_steps_of_its_own_stays()
        {
            int flowId = await _recording.SetUpAsync();
            await _recording.RecordAsync(flowId);
            await _app.CallAsync<FlowGenerationResultDto>("Recording.importDraft", flowId);

            (await _app.CallAsync<bool>("Recording.discard", new RecordingDiscardDto { FlowId = flowId })).ShouldBeFalse();

            (await FlowCountAsync()).ShouldBe(1);
        }

        [Fact]
        public async Task One_still_going_on_is_stopped_and_no_flow_is_touched()
        {
            await _recording.StartAsync(await _recording.SetUpAsync());
            _recording.Click();

            await _app.DoAsync("Recording.discard", new RecordingDiscardDto());

            _app.Input.Calls[^1].ShouldBe("stop text");
            (await _app.RefusedAsync("Recording.pause")).ShouldBe("Nothing is being recorded.");
            (await FlowCountAsync()).ShouldBe(1);
        }
    }
}
