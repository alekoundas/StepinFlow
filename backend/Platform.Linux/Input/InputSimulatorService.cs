using Core.Enums;
using Core.Enums.Business;
using Core.Ports;
using Platform.Linux.RemoteDesktop;
using System.Drawing;
using System.Text;

namespace Platform.Linux.Input
{
    /// <summary>
    /// The mouse and keyboard through the RemoteDesktop session: keys by their place, as Linux evdev
    /// codes, and typed text by keysym, which the desktop finds on the active layout.
    /// </summary>
    public sealed class InputSimulatorService : IInputSimulatorService
    {
        // What steps put down and nothing has let go of yet, in the order it went down.
        private readonly List<int> _heldKeys = new List<int>();
        private readonly List<int> _heldButtons = new List<int>();
        private readonly Lock _heldLock = new Lock();

        // Target apps process the move asynchronously, so pressing in the same tick can register
        // the click at the previous position.
        private const int MOVE_SETTLE_MS = 16;

        // Well inside GTK's and Qt's 400 ms, and far enough apart that the two presses are not
        // swallowed as one.
        private const int DOUBLE_CLICK_GAP_MS = 40;

        // A real wheel sends one event per notch. Apps that count events rather than add up their
        // size take one big event as a single notch.
        private const int SCROLL_NOTCH_GAP_MS = 20;

        private readonly IMouseService _mouse;
        private readonly RemoteDesktopSession _session;

        public InputSimulatorService(IMouseService mouse, RemoteDesktopSession session)
        {
            _mouse = mouse;
            _session = session;
        }

        public Point CursorPosition()
        {
            return _mouse.CursorPosition();
        }

        public bool MoveCursor(int x, int y)
        {
            return _mouse.MoveCursor(x, y);
        }

        public void SimulateMouseClick(int x, int y, CursorButtonTypeEnum button)
        {
            int pressed = LinuxInputMap.Button(button);

            MoveCursor(x, y);
            Thread.Sleep(MOVE_SETTLE_MS);

            _session.PressButton(pressed, true);
            _session.PressButton(pressed, false);
        }

        public void SimulateMouseDoubleClick(int x, int y, CursorButtonTypeEnum button)
        {
            int pressed = LinuxInputMap.Button(button);

            MoveCursor(x, y);
            Thread.Sleep(MOVE_SETTLE_MS);

            _session.PressButton(pressed, true);
            _session.PressButton(pressed, false);

            Thread.Sleep(DOUBLE_CLICK_GAP_MS);

            _session.PressButton(pressed, true);
            _session.PressButton(pressed, false);
        }

        public void SimulateMouseDown(int x, int y, CursorButtonTypeEnum button)
        {
            int pressed = LinuxInputMap.Button(button);

            MoveCursor(x, y);
            Thread.Sleep(MOVE_SETTLE_MS);

            _session.PressButton(pressed, true);

            lock (_heldLock)
                _heldButtons.Add(pressed);
        }

        public void SimulateMouseUp(int x, int y, CursorButtonTypeEnum button)
        {
            int pressed = LinuxInputMap.Button(button);

            MoveCursor(x, y);
            Thread.Sleep(MOVE_SETTLE_MS);

            _session.PressButton(pressed, false);

            lock (_heldLock)
                _heldButtons.Remove(pressed);
        }

        // One discrete step per notch; the session's sign is positive down or right.
        public void SimulateMouseScroll(int x, int y, CursorScrollDirectionTypeEnum direction, int notches, CancellationToken ct)
        {
            bool isHorizontal = direction == CursorScrollDirectionTypeEnum.LEFT || direction == CursorScrollDirectionTypeEnum.RIGHT;

            int step = 1;
            if (direction == CursorScrollDirectionTypeEnum.UP || direction == CursorScrollDirectionTypeEnum.LEFT)
                step = -1;

            MoveCursor(x, y);
            Thread.Sleep(MOVE_SETTLE_MS);

            for (int i = 0; i < notches; i++)
            {
                // Stop lands between notches, so a long scroll does not hold the execution up.
                if (i > 0 && ct.WaitHandle.WaitOne(SCROLL_NOTCH_GAP_MS))
                    return;

                _session.Scroll(isHorizontal, step);
            }
        }

        public void SimulateMouseDrag(int fromX, int fromY, int toX, int toY, CursorButtonTypeEnum button)
        {
            int pressed = LinuxInputMap.Button(button);

            MoveCursor(fromX, fromY);
            Thread.Sleep(MOVE_SETTLE_MS);

            _session.PressButton(pressed, true);
            Thread.Sleep(MOVE_SETTLE_MS);

            // Applications that follow a drag need to see the cursor move while the button is down.
            MoveInSteps(fromX, fromY, toX, toY);

            _session.PressButton(pressed, false);
        }

        // A character with no keysym, a control character, types nothing.
        public void SimulateKeyboard(string text)
        {
            foreach (Rune character in text.EnumerateRunes())
            {
                int keysym = LinuxInputMap.Keysym(character);
                if (keysym == LinuxInputMap.UNMAPPED)
                    continue;

                _session.PressKeysym(keysym, true);
                _session.PressKeysym(keysym, false);
            }
        }

        // A key nothing can press is a step that does nothing, which the validator catches.
        public void SimulateKeyPress(KeyCodeEnum key)
        {
            int pressed = LinuxInputMap.Key(key);
            if (pressed == LinuxInputMap.UNMAPPED)
                return;

            _session.PressKey(pressed, true);
            _session.PressKey(pressed, false);
        }

        public void SimulateKeyCombination(IReadOnlyList<KeyCodeEnum> modifiers, KeyCodeEnum key)
        {
            List<int> held = modifiers.Select(LinuxInputMap.Key).Where(x => x != LinuxInputMap.UNMAPPED).ToList();
            int pressed = LinuxInputMap.Key(key);

            foreach (int modifier in held)
                _session.PressKey(modifier, true);

            if (pressed != LinuxInputMap.UNMAPPED)
            {
                _session.PressKey(pressed, true);
                _session.PressKey(pressed, false);
            }

            // Let go in the order a hand would, so nothing is left held if the app is watching the
            // modifiers rather than the combination.
            for (int i = held.Count - 1; i >= 0; i--)
                _session.PressKey(held[i], false);
        }

        public void SimulateKeysDown(IReadOnlyList<KeyCodeEnum> keys)
        {
            foreach (KeyCodeEnum key in keys)
            {
                int pressed = LinuxInputMap.Key(key);
                if (pressed == LinuxInputMap.UNMAPPED)
                    continue;

                _session.PressKey(pressed, true);

                lock (_heldLock)
                    _heldKeys.Add(pressed);
            }
        }

        public void SimulateKeysUp(IReadOnlyList<KeyCodeEnum> keys)
        {
            for (int i = keys.Count - 1; i >= 0; i--)
            {
                int released = LinuxInputMap.Key(keys[i]);
                if (released == LinuxInputMap.UNMAPPED)
                    continue;

                _session.PressKey(released, false);

                lock (_heldLock)
                    _heldKeys.Remove(released);
            }
        }

        // The engine calls it as every execution ends. A session that is gone took its held keys
        // with it.
        public void ReleaseHeld()
        {
            List<int> keys;
            List<int> buttons;
            lock (_heldLock)
            {
                keys = _heldKeys.ToList();
                buttons = _heldButtons.ToList();
                _heldKeys.Clear();
                _heldButtons.Clear();
            }

            // It runs as an execution ends, failed or not, so it must not throw over the failure.
            try
            {
                if (_session.IsOpen())
                {
                    for (int i = keys.Count - 1; i >= 0; i--)
                        _session.PressKey(keys[i], false);

                    foreach (int button in buttons)
                        _session.PressButton(button, false);
                }
            }
            catch (InvalidOperationException ex)
            {
                Console.Error.WriteLine("[Input] The held keys could not be let go: " + ex.Message);
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // A drag's path in twenty moves, so the application under it sees the pointer travel.
        private void MoveInSteps(int fromX, int fromY, int toX, int toY)
        {
            const int steps = 20;

            for (int i = 1; i <= steps; i++)
            {
                int x = fromX + (toX - fromX) * i / steps;
                int y = fromY + (toY - fromY) * i / steps;

                MoveCursor(x, y);
                Thread.Sleep(MOVE_SETTLE_MS);
            }
        }
    }
}
