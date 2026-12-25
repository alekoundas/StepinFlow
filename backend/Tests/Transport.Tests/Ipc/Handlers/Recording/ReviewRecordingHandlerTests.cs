using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What the tester decided in Review. The drafts' tests show what is made of it.</summary>
    public sealed class ReviewRecordingHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;

        public ReviewRecordingHandlerTests()
        {
            _recording = new TestRecording(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Only_a_ready_recordings_own_actions_can_be_reviewed()
        {
            ReviewedRecordingDto another = new ReviewedRecordingDto { Actions = [new ReviewedActionDto { ActionIndex = 2 }] };
            (await _app.RefusedAsync("Recording.review", another)).ShouldBe("The recording is not ready to review yet.");

            await _recording.RecordAsync(await _recording.SetUpAsync());

            (await _app.RefusedAsync("Recording.review", another)).ShouldBe("The review names an action the recording does not have.");
        }
    }
}
