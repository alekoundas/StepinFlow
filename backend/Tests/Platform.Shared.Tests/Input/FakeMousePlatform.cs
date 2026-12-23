using System.Drawing;
using Core.Enums;
using Core.Ports;

namespace Platform.Shared.Tests.Input
{
    /// <summary>The mouse the listener asks: it counts who follows the cursor. A listener never presses, so a press fails the test.</summary>
    public sealed class FakeMousePlatform : IMousePlatform
    {
        public int Followers { get; private set; }

        /// <summary>Null where nothing knows, as on Linux with desktop control off.</summary>
        public Point? Cursor { get; set; } = Point.Empty;

        public uint LinesPerNotch { get; set; }

        public Point CursorPosition()
        {
            if (Cursor == null)
                throw new InvalidOperationException("Desktop control is off.");

            return Cursor.Value;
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

        public string? MoveCursor(int x, int y)
        {
            throw new NotImplementedException();
        }

        public void ButtonDown(CursorButtonTypeEnum button)
        {
            throw new NotImplementedException();
        }

        public void ButtonUp(CursorButtonTypeEnum button)
        {
            throw new NotImplementedException();
        }

        public void ScrollNotch(CursorScrollDirectionTypeEnum direction)
        {
            throw new NotImplementedException();
        }
    }
}
