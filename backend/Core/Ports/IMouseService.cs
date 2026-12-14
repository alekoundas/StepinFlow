using System.Drawing;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)


    /// <summary>
    /// What the input services need from the system beyond pressing keys and buttons: where the
    /// cursor is, a move in physical pixels, and how far a notch of the wheel scrolls.
    /// SharpHook presses them on Windows.
    /// </summary>
    public interface IMouseService
    {
        /// <summary>Where the cursor actually is, in physical pixels.</summary>
        Point CursorPosition();

        /// <summary>Moves the cursor to an absolute point, in physical pixels. False when it could not.</summary>
        bool MoveCursor(int x, int y);

        /// <summary>The lines, or characters sideways, one notch of the wheel scrolls in the system's mouse settings.</summary>
        uint ScrollPerNotch(bool isHorizontal);

        /// <summary>
        /// Keeps <see cref="CursorPosition"/> current until the matching stop, for the presses the
        /// hook hears. Counted, so overlapping callers each keep it for as long as they need.
        /// </summary>
        void StartFollowingCursor();
        void StopFollowingCursor();
    }
}
