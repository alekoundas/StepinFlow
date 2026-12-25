using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Show, beside a location: the cursor goes there.</summary>
    public sealed class SystemMoveCursorHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_cursor_goes_there()
        {
            await _app.DoAsync("System.moveCursor", new ScreenPointDto { X = -12, Y = 34 });

            _app.Mouse.Actions.ShouldBe(["move -12,34"]);
        }

        [Fact]
        public async Task A_place_it_cannot_reach_says_why()
        {
            _app.Mouse.Reaches = x => false;

            (await _app.RefusedAsync("System.moveCursor", new ScreenPointDto { X = 9999, Y = 0 })).ShouldBe("9999,0 is out of reach.");
        }
    }
}
