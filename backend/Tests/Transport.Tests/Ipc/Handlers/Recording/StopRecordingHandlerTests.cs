using Core.Enums;
using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Stop, from the bar or the page: the recording is worked through after it has answered.</summary>
    public sealed class StopRecordingHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;

        public StopRecordingHandlerTests()
        {
            _recording = new TestRecording(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Nothing_is_listened_to_any_more_and_each_stage_is_told_until_it_is_ready()
        {
            await _recording.StartAsync(await _recording.SetUpAsync());
            _recording.Click();

            RecordingResultDto recording = await _recording.StopAsync();
            _recording.Click();

            recording.Actions.Count.ShouldBe(1);
            _app.Input.Calls.TakeLast(3).ShouldBe(["hold back 0", "stop mouse", "stop text"]);
            lock (_app.Broadcasts.Sent)
            {
                _app.Broadcasts.Sent.Select(x => x.Payload).OfType<RecordingProgressDto>().Select(x => x.Stage).Distinct()
                    .ShouldBe([RecordingStageEnum.NONE, RecordingStageEnum.FINDING_ELEMENTS, RecordingStageEnum.GROUPING_CLICKS, RecordingStageEnum.READING_SCREENS]);
            }
        }

        // The page's Stop after the bar's hotkey.
        [Fact]
        public async Task A_recording_stopped_already_is_left_as_it_is()
        {
            await _recording.StartAsync(await _recording.SetUpAsync());
            _recording.Click();
            await _recording.StopAsync();

            await _app.DoAsync("Recording.stop");

            (await _app.CallAsync<RecordingResultDto>("Recording.getResult")).Actions.Count.ShouldBe(1);
        }
    }
}
