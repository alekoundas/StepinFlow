using Core.Enums;
using System.Drawing;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)


    /// <summary>
    /// The system's mouse: where the cursor is, a move in physical pixels, and the buttons and the wheel one
    /// press at a time. Business makes the clicks, drags and scrolls of them.
    ///
    /// Each system presses its own way: Windows through SharpHook, Linux through the desktop's RemoteDesktop session.
    /// </summary>
    public interface IMousePlatform
    {
        /// <summary>Where the cursor actually is, in physical pixels.</summary>
        Point CursorPosition();

        /// <summary>Moves the cursor to an absolute point, in physical pixels. Null once moved, otherwise why not, for the step to show.</summary>
        string? MoveCursor(int x, int y);

        void ButtonDown(CursorButtonTypeEnum button);
        void ButtonUp(CursorButtonTypeEnum button);

        void ScrollNotch(CursorScrollDirectionTypeEnum direction);

        /// <summary>The lines, or characters sideways, one notch of the wheel scrolls in the system's mouse settings.</summary>
        uint ScrollPerNotch(bool isHorizontal);

        /// <summary>
        /// Keeps <see cref="CursorPosition"/> current until the matching stop, for the presses the hook hears. 
        /// Counted, so overlapping callers keep it for as long as they need.
        /// </summary>
        void StartFollowingCursor();
        void StopFollowingCursor();
    }
}
