using System.Drawing;

using Core.Enums;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>A mouse that moves nothing on the PC: what it was asked, in order, where its cursor is and who follows it.</summary>
    public sealed class FakeMousePlatform : IMousePlatform
    {
        public List<string> Actions { get; } = new List<string>();

        /// <summary>Null where nothing knows, as on Linux with desktop control off.</summary>
        public Point? Cursor { get; set; } = Point.Empty;

        public int Followers { get; private set; }

        public uint LinesPerNotch { get; set; }

        /// <summary>False for a point no monitor covers.</summary>
        public Func<Point, bool> Reaches { get; set; } = x => true;

        public Action? OnScroll { get; set; }

        public Point CursorPosition()
        {
            if (Cursor == null)
                throw new InvalidOperationException("Desktop control is off.");

            return Cursor.Value;
        }

        public string? MoveCursor(int x, int y)
        {
            Actions.Add($"move {x},{y}");

            Point point = new Point(x, y);
            if (!Reaches(point))
                return $"{x},{y} is out of reach.";

            Cursor = point;
            return null;
        }

        public void ButtonDown(CursorButtonTypeEnum button)
        {
            Actions.Add($"{button} down");
        }

        public void ButtonUp(CursorButtonTypeEnum button)
        {
            Actions.Add($"{button} up");
        }

        public void ScrollNotch(CursorScrollDirectionTypeEnum direction)
        {
            Actions.Add($"scroll {direction}");
            OnScroll?.Invoke();
        }

        public uint ScrollPerNotch(bool isHorizontal)
        {
            return LinesPerNotch;
        }

        public void StartFollowingCursor()
        {
            Followers++;
        }

        public void StopFollowingCursor()
        {
            Followers--;
        }
    }
}
