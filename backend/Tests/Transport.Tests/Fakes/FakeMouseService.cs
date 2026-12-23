using System.Drawing;

using Business.Input;
using Core.Enums;

namespace Transport.Tests.Fakes
{
    /// <summary>
    /// The cursor as a list of where it was moved and dragged, one line each. Anything else it is
    /// told to do fails the test.
    /// </summary>
    public sealed class FakeMouseService : IMouseService
    {
        public List<string> Actions { get; } = new List<string>();

        // Why the cursor does not get there, as with an elevated window in front. Null gets there.
        public string? CannotMove { get; set; }

        public string? MoveCursor(int x, int y)
        {
            Actions.Add($"move {x},{y}");
            return CannotMove;
        }

        public Task<string?> DragAsync(Point from, Point to, CursorButtonTypeEnum button)
        {
            Actions.Add($"drag {from.X},{from.Y} to {to.X},{to.Y} {button}");
            return Task.FromResult(CannotMove);
        }

        public Point CursorPosition()
        {
            throw new NotImplementedException();
        }

        public Task ClickAsync(CursorButtonTypeEnum button)
        {
            throw new NotImplementedException();
        }

        public Task DoubleClickAsync(CursorButtonTypeEnum button)
        {
            throw new NotImplementedException();
        }

        public Task HoldButtonAsync(CursorButtonTypeEnum button)
        {
            throw new NotImplementedException();
        }

        public Task ReleaseButtonAsync(CursorButtonTypeEnum button)
        {
            throw new NotImplementedException();
        }

        public Task ScrollAsync(CursorScrollDirectionTypeEnum direction, int notches, CancellationToken ct)
        {
            throw new NotImplementedException();
        }

        public void ReleaseHeld()
        {
            throw new NotImplementedException();
        }
    }
}
