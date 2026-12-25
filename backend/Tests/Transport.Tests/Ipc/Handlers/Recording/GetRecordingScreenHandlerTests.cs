using System.Drawing;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The picture Review shows beside an action.</summary>
    public sealed class GetRecordingScreenHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;

        public GetRecordingScreenHandlerTests()
        {
            _recording = new TestRecording(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // Typing takes no screenshot of its own.
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public async Task A_click_shows_its_window_and_what_was_typed_after_it_the_same(int actionIndex)
        {
            RawImage screen = TestPicture.Noise(1000, 800);
            RawImage window = RawImageHelper.Crop(screen, new Rectangle(0, 0, 1000, 800), new Rectangle(100, 100, 800, 600));
            await _recording.RecordAsync(await _recording.SetUpAsync());

            RecordingScreenDto shown = await _app.CallAsync<RecordingScreenDto>("Recording.getScreen", actionIndex);

            (shown.ActionIndex, shown.X, shown.Y, shown.Width, shown.Height, shown.Dpi).ShouldBe((0, 100, 100, 800, 600, 96));
            shown.Image.ShouldBe(_app.Png(window));
        }

        [Fact]
        public async Task With_no_click_before_it_there_is_none()
        {
            (await _app.CallNullableAsync<RecordingScreenDto>("Recording.getScreen", 0)).ShouldBeNull();
            await _recording.StartAsync(await _recording.SetUpAsync());
            _recording.Type("abc");
            await _recording.StopAsync();

            (await _app.CallNullableAsync<RecordingScreenDto>("Recording.getScreen", 0)).ShouldBeNull();
        }
    }
}
