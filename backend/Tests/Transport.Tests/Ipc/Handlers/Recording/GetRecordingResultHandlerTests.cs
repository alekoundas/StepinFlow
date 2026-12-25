using Core.Enums;
using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What Review opens on.</summary>
    public sealed class GetRecordingResultHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;

        public GetRecordingResultHandlerTests()
        {
            _recording = new TestRecording(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // The element's place is inside the window, which stands at 100,100.
        [Fact]
        public async Task Each_action_comes_with_what_it_pressed()
        {
            RecordingResultDto recording = await _recording.RecordAsync(await _recording.SetUpAsync());

            recording.Actions.Select(x => (x.Index, x.Kind, x.Text)).ShouldBe([(0, RecordedActionKindEnum.CLICK, null), (1, RecordedActionKindEnum.TYPING, "abc")]);
            (recording.Actions[0].LocationX, recording.Actions[0].LocationY, recording.Actions[0].WindowTitle, recording.Actions[0].Window).ShouldBe((500, 400, "Shop", RecordedWindowEnum.MAIN_AREA));
            ClickedElementDto element = recording.ClickedElements.ShouldHaveSingleItem();
            (element.ActionIndex, element.FoundBy, element.Text).ShouldBe((0, ElementFoundByEnum.APPLICATION, "Checkout"));
            (element.X, element.Y, element.Width, element.Height).ShouldBe((350, 280, 100, 40));
            PressedElementDto pressed = recording.PressedElements.ShouldHaveSingleItem();
            (pressed.ActionIndex, pressed.Role, pressed.Name).ShouldBe((0, "button", "Checkout"));
            recording.PressNames.ShouldBe(new Dictionary<int, string> { [0] = "Checkout" });
        }

        [Fact]
        public async Task Until_it_has_been_worked_through_it_is_refused()
        {
            (await _app.RefusedAsync("Recording.getResult")).ShouldBe("The recording is not ready yet.");
            await _recording.StartAsync(await _recording.SetUpAsync());

            (await _app.RefusedAsync("Recording.getResult")).ShouldBe("The recording is not ready yet.");
        }
    }
}
