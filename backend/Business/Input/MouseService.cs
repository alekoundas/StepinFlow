using Core.Enums;
using Core.Ports;
using System.Drawing;

namespace Business.Input
{
    /// <summary>
    /// Clicks, drags and scrolls made of the system's single presses
    /// </summary>
    internal sealed class MouseService : IMouseService
    {
        // Programs take a move in their own time: a press sent at once can land where the cursor was before.
        private static readonly TimeSpan MOVE_SETTLE = TimeSpan.FromMilliseconds(16);

        // A program that follows a drag has to see the cursor travel, not jump.
        private const int DRAG_MOVES = 20;

        private readonly IMousePlatform _mousePlatform;
        private readonly TimeProvider _timeProvider;

        // What steps put down and nothing has let go of yet.
        private readonly List<CursorButtonTypeEnum> _heldButtons = new List<CursorButtonTypeEnum>();
        private readonly Lock _heldLock = new Lock();

        public MouseService(IMousePlatform mousePlatform, TimeProvider timeProvider)
        {
            _mousePlatform = mousePlatform;
            _timeProvider = timeProvider;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public Point CursorPosition()
        {
            return _mousePlatform.CursorPosition();
        }

        public string? MoveCursor(int x, int y)
        {
            return _mousePlatform.MoveCursor(x, y);
        }

        public async Task ClickAsync(CursorButtonTypeEnum button)
        {
            await Task.Delay(MOVE_SETTLE, _timeProvider);

            _mousePlatform.ButtonDown(button);
            _mousePlatform.ButtonUp(button);
        }

        public async Task DoubleClickAsync(CursorButtonTypeEnum button)
        {
            await Task.Delay(MOVE_SETTLE, _timeProvider);

            _mousePlatform.ButtonDown(button);
            _mousePlatform.ButtonUp(button);

            await Task.Delay(TimeSpan.FromMilliseconds(40), _timeProvider);

            _mousePlatform.ButtonDown(button);
            _mousePlatform.ButtonUp(button);
        }

        public async Task HoldButtonAsync(CursorButtonTypeEnum button)
        {
            await Task.Delay(MOVE_SETTLE, _timeProvider);

            _mousePlatform.ButtonDown(button);

            lock (_heldLock)
                _heldButtons.Add(button);
        }

        public async Task ReleaseButtonAsync(CursorButtonTypeEnum button)
        {
            await Task.Delay(MOVE_SETTLE, _timeProvider);

            _mousePlatform.ButtonUp(button);

            lock (_heldLock)
                _heldButtons.Remove(button);
        }

        public async Task<string?> DragAsync(Point from, Point to, CursorButtonTypeEnum button)
        {
            string? whyNot = _mousePlatform.MoveCursor(from.X, from.Y);
            if (whyNot != null)
                return whyNot;

            await HoldButtonAsync(button);

            // Between two screens the way can cross a gap, so only the last move says whether it got there.
            for (int i = 1; i <= DRAG_MOVES; i++)
            {
                await Task.Delay(MOVE_SETTLE, _timeProvider);

                int x = from.X + (to.X - from.X) * i / DRAG_MOVES;
                int y = from.Y + (to.Y - from.Y) * i / DRAG_MOVES;
                whyNot = _mousePlatform.MoveCursor(x, y);
            }

            await ReleaseButtonAsync(button);

            return whyNot;
        }

        public async Task ScrollAsync(CursorScrollDirectionTypeEnum direction, int notches, CancellationToken ct)
        {
            await Task.Delay(MOVE_SETTLE, _timeProvider, ct);

            for (int i = 0; i < notches; i++)
            {
                if (i > 0)
                    await Task.Delay(TimeSpan.FromMilliseconds(20), _timeProvider, ct);

                _mousePlatform.ScrollNotch(direction);
            }
        }

        public void ReleaseHeld()
        {
            List<CursorButtonTypeEnum> buttons;
            lock (_heldLock)
            {
                buttons = _heldButtons.ToList();
                _heldButtons.Clear();
            }

            foreach (CursorButtonTypeEnum button in buttons)
                _mousePlatform.ButtonUp(button);
        }
    }
}
