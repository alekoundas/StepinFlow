using Core.Enums;
using System.Drawing;

namespace Business.Input
{
    /// <summary>
    /// The mouse, for every step and form that uses it. A click, a hold, a release or a scroll happens where
    /// the cursor already is.
    /// </summary>
    public interface IMouseService
    {
        /// <summary>Where the cursor actually is, in physical pixels.</summary>
        Point CursorPosition();

        /// <summary>Moves the cursor to a point, in physical pixels. Return Null once moved, otherwise why not.</summary>
        string? MoveCursor(int x, int y);

        Task ClickAsync(CursorButtonTypeEnum button);
        Task DoubleClickAsync(CursorButtonTypeEnum button);

        Task HoldButtonAsync(CursorButtonTypeEnum button);
        Task ReleaseButtonAsync(CursorButtonTypeEnum button);

        /// <summary>
        /// Presses at one point, moves to the other and lets go there. 
        /// Null once done, otherwise why not.
        /// A Stop waits for it.
        /// </summary>
        Task<string?> DragAsync(Point from, Point to, CursorButtonTypeEnum button);

        /// <summary>Turns the wheel whole notches.</summary>
        Task ScrollAsync(CursorScrollDirectionTypeEnum direction, int notches, CancellationToken ct);

        /// <summary> Lets go of every button held. </summary>
        void ReleaseHeld();
    }
}
