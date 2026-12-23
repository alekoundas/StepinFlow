using System.Drawing;

using Business.Input;
using Core.Enums;

namespace Business.Tests.Fakes
{
    /// <summary>The mouse as a list of what it was told to do, one line each.</summary>
    public sealed class FakeMouseService : IMouseService
    {
        public List<string> Actions { get; } = new List<string>();
        public Point Position { get; set; }

        // Why the cursor does not get there, as with an elevated window in front. Null gets there.
        public string? CannotMove { get; set; }

        public Point CursorPosition()
        {
            return Position;
        }

        public string? MoveCursor(int x, int y)
        {
            Actions.Add($"move {x},{y}");

            if (CannotMove == null)
                Position = new Point(x, y);

            return CannotMove;
        }

        public Task ClickAsync(CursorButtonTypeEnum button)
        {
            Actions.Add($"click {button}");
            return Task.CompletedTask;
        }

        public Task DoubleClickAsync(CursorButtonTypeEnum button)
        {
            Actions.Add($"double click {button}");
            return Task.CompletedTask;
        }

        public Task HoldButtonAsync(CursorButtonTypeEnum button)
        {
            Actions.Add($"hold {button}");
            return Task.CompletedTask;
        }

        public Task ReleaseButtonAsync(CursorButtonTypeEnum button)
        {
            Actions.Add($"release {button}");
            return Task.CompletedTask;
        }

        public Task<string?> DragAsync(Point from, Point to, CursorButtonTypeEnum button)
        {
            Actions.Add($"drag {from.X},{from.Y} to {to.X},{to.Y} {button}");
            return Task.FromResult(CannotMove);
        }

        public Task ScrollAsync(CursorScrollDirectionTypeEnum direction, int notches, CancellationToken ct)
        {
            Actions.Add($"scroll {direction} {notches}");
            return Task.CompletedTask;
        }

        public void ReleaseHeld()
        {
            Actions.Add("release everything held");
        }
    }
}
