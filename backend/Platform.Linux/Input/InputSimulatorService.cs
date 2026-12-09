using Core.Enums;
using Core.Enums.Business;
using Core.Ports;
using System.Drawing;

namespace Platform.Linux.Input
{
    /// <summary>
    /// Stands in until phase 16.1 presses through the RemoteDesktop portal: refuses every press.
    /// </summary>
    public sealed class InputSimulatorService : IInputSimulatorService
    {
        private const string NOT_ON_LINUX_YET = "Pressing keys and mouse buttons is not available on Linux yet.";

        public Point CursorPosition()
        {
            return Point.Empty;
        }

        public bool MoveCursor(int x, int y)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateMouseClick(int x, int y, CursorButtonTypeEnum button)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateMouseDoubleClick(int x, int y, CursorButtonTypeEnum button)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateMouseDown(int x, int y, CursorButtonTypeEnum button)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateMouseUp(int x, int y, CursorButtonTypeEnum button)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateMouseScroll(int x, int y, CursorScrollDirectionTypeEnum direction, int notches, CancellationToken ct)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateMouseDrag(int fromX, int fromY, int toX, int toY, CursorButtonTypeEnum button)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateKeyboard(string text)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateKeyPress(KeyCodeEnum key)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateKeyCombination(IReadOnlyList<KeyCodeEnum> modifiers, KeyCodeEnum key)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateKeysDown(IReadOnlyList<KeyCodeEnum> keys)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public void SimulateKeysUp(IReadOnlyList<KeyCodeEnum> keys)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        // The engine calls it after every execution, and nothing was ever put down.
        public void ReleaseHeld()
        {
        }
    }
}
