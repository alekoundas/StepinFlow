using Core.Enums;
using Core.Enums.Business;
using System.Drawing;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)


    /// <summary>
    /// Driving the real mouse and keyboard.
    /// Points are absolute.
    /// 
    /// Each system presses its own way: Windows through SharpHook, Linux through the desktop's RemoteDesktop session.
    /// </summary>
    public interface IInputSimulatorService
    {
        Point CursorPosition();

        bool MoveCursor(int x, int y);

        void SimulateMouseClick(int x, int y, CursorButtonTypeEnum button);
        void SimulateMouseDoubleClick(int x, int y, CursorButtonTypeEnum button);
        void SimulateMouseDown(int x, int y, CursorButtonTypeEnum button);
        void SimulateMouseUp(int x, int y, CursorButtonTypeEnum button);
        /// <summary>Turns the wheel whole notches, or tilts it for left and right. Each platform turns a notch into its own wheel units.</summary>
        void SimulateMouseScroll(int x, int y, CursorScrollDirectionTypeEnum direction, int notches, CancellationToken ct);
        void SimulateMouseDrag(int fromX, int fromY, int toX, int toY, CursorButtonTypeEnum button);

        /// <summary>
        /// Types the text: Windows any character, Linux those the active keyboard layout has. Null once
        /// typed, or stopped; otherwise why none of it was, for the step to show.
        /// </summary>
        string? SimulateKeyboard(string text, CancellationToken ct);
        void SimulateKeyPress(KeyCodeEnum key);
        void SimulateKeyCombination(IReadOnlyList<KeyCodeEnum> modifiers, KeyCodeEnum key);

        /// <summary>Puts the keys down in order and leaves them down, for the steps that follow.</summary>
        void SimulateKeysDown(IReadOnlyList<KeyCodeEnum> keys);

        /// <summary>Lets the keys back up, last down first up.</summary>
        void SimulateKeysUp(IReadOnlyList<KeyCodeEnum> keys);

        /// <summary>
        /// Lets go of every key and mouse button a step put down and none let go of. What an
        /// execution does as it ends, however it ends, so a failure between a hold and its release
        /// does not leave Ctrl down on the machine.
        /// </summary>
        void ReleaseHeld();
    }
}
