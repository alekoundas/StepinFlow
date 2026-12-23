using System.Drawing;
using Core.Enums;
using Core.Ports;

namespace Platform.Shared.Tests.Input
{
    /// <summary>The mouse the recorder asks: it counts who follows the cursor. A recorder never presses, so a press fails the test.</summary>
    public sealed class FakeMousePlatform : IMousePlatform
    {
        public int Followers { get; private set; }

        public Point CursorPosition()
        {
            return Point.Empty;
        }

        public uint ScrollPerNotch(bool isHorizontal)
        {
            return 0;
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
