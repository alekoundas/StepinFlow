using Core.Enums;
using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The recording bar's buttons while it records: Pause, Resume and Stage.</summary>
    public sealed class RecordingBarHandlersTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;

        public RecordingBarHandlersTests()
        {
            _recording = new TestRecording(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task What_is_pressed_while_it_is_paused_is_not_recorded()
        {
            await _recording.StartAsync(await _recording.SetUpAsync());

            await _app.DoAsync("Recording.pause");
            _recording.Click();
            await _app.DoAsync("Recording.resume");
            _recording.Type("abc");
            RecordingResultDto recording = await _recording.StopAsync();

            recording.Actions.Select(x => (x.Kind, x.Text)).ShouldBe([(RecordedActionKindEnum.TYPING, "abc")]);
            StatesSent().ShouldBe([RecordingStateEnum.RECORDING, RecordingStateEnum.PAUSED, RecordingStateEnum.RECORDING, RecordingStateEnum.PROCESSING, RecordingStateEnum.READY]);
        }

        [Fact]
        public async Task A_stage_is_marked_between_what_came_before_and_after_it()
        {
            await _recording.StartAsync(await _recording.SetUpAsync());

            _recording.Click();
            await _app.DoAsync("Recording.markStage");
            _recording.Type("abc");
            RecordingResultDto recording = await _recording.StopAsync();

            recording.Actions.Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.CLICK, RecordedActionKindEnum.STAGE, RecordedActionKindEnum.TYPING]);
        }

        [Theory]
        [InlineData("Recording.pause")]
        [InlineData("Recording.resume")]
        [InlineData("Recording.markStage")]
        public async Task With_nothing_recording_they_are_refused(string action)
        {
            (await _app.RefusedAsync(action)).ShouldBe("Nothing is being recorded.");
        }

        // Each state once, however often it was sent.
        private List<RecordingStateEnum> StatesSent()
        {
            List<RecordingStateEnum> states = new List<RecordingStateEnum>();
            lock (_app.Broadcasts.Sent)
            {
                foreach (RecordingProgressDto progress in _app.Broadcasts.Sent.Select(x => x.Payload).OfType<RecordingProgressDto>())
                {
                    if (states.Count == 0 || states[^1] != progress.State)
                        states.Add(progress.State);
                }
            }

            return states;
        }
    }
}
