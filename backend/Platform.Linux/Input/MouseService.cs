using Core.Ports;
using System.Drawing;

namespace Platform.Linux.Input
{
    /// <summary>
    /// Stands in until phase 16.1 reads the cursor from the portal's stream: knows nowhere and
    /// refuses to move it.
    /// </summary>
    public sealed class MouseService : IMouseService
    {
        private const string NOT_ON_LINUX_YET = "Moving the cursor is not available on Linux yet.";

        public Point CursorPosition()
        {
            return Point.Empty;
        }

        public bool MoveCursor(int x, int y)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public uint ScrollPerNotch(bool isHorizontal)
        {
            return 0;
        }
    }
}
