using Core.Enums.Business;
using Core.Ports;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.Input
{
    /// <summary>
    /// The keyboard through the RemoteDesktop session: keys by their place, as Linux evdev codes, and
    /// typed text on the active layout, on GNOME by keysym, whose key GNOME finds there, and on KDE by
    /// the keys that type it there.
    /// </summary>
    public sealed class KeyboardPlatform : IKeyboardPlatform
    {
        private const string NOT_TYPED = "The text could not be typed: ";

        // A program takes an accented letter ahead of the keys still in its queue, so each press of one
        // waits this long after the presses before it, as a hand would.
        private const int ACCENT_PAUSE_MS = 100;

        private readonly RemoteDesktopSession _session;
        private readonly IActiveLayout _activeLayout;
        private readonly TimeProvider _timeProvider;
        private readonly bool _isGnome = LinuxDesktop.IsGnome();

        public KeyboardPlatform(RemoteDesktopSession session, IActiveLayout activeLayout, TimeProvider timeProvider)
        {
            _session = session;
            _activeLayout = activeLayout;
            _timeProvider = timeProvider;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public void KeyDown(KeyCodeEnum key)
        {
            int code = LinuxInputMap.Key(key);
            if (code != LinuxInputMap.UNMAPPED)
                _session.PressKey(code, true);
        }

        public void KeyUp(KeyCodeEnum key)
        {
            int code = LinuxInputMap.Key(key);
            if (code != LinuxInputMap.UNMAPPED)
                _session.PressKey(code, false);
        }

        // A control character other than a line break, a tab or a backspace types nothing.
        public string? TypeText(string text, CancellationToken ct)
        {
            // As any press does, on a desktop StepinFlow does not drive.
            if (_session.UnsupportedReason().Length > 0)
                throw new InvalidOperationException(_session.UnsupportedReason());

            KeyboardLayout layout;
            try
            {
                // GNOME may still be switching it after a shortcut.
                if (_isGnome)
                    layout = KeyboardLayouts.ReadActiveFor(text, ReadActiveLayout, _session.WaitForPresses, _timeProvider, ct);
                else
                    layout = ReadActiveLayout();
            }
            catch (InvalidOperationException ex)
            {
                return NOT_TYPED + ex.Message;
            }

            List<string> untypable = KeyboardLayouts.Untypable(text, layout);
            if (untypable.Count > 0)
                return NOT_TYPED + $"the active keyboard layout, {layout.Name}, does not have {string.Join(" ", untypable)}. StepinFlow types on the active layout only, so switch to one that has the whole text.";

            foreach (List<int> keysyms in KeyboardLayouts.Presses(text, layout))
            {
                // Before a letter, so the pauses do not hold a Stop up and no accent is left without its letter.
                if (ct.IsCancellationRequested)
                    return null;

                foreach (int keysym in keysyms)
                {
                    if (keysyms.Count > 1)
                    {
                        _session.WaitForPresses();
                        Thread.Sleep(ACCENT_PAUSE_MS);
                    }

                    if (_isGnome)
                    {
                        // GNOME holds the layout's Shift or AltGr for it.
                        _session.PressKeysym(keysym, true);
                        _session.PressKeysym(keysym, false);
                    }
                    else
                    {
                        PressStroke(layout.Strokes[keysym]);
                    }
                }
            }

            return null;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Anew for each text, as the person may have switched since. Throws why the desktop does not say.
        private KeyboardLayout ReadActiveLayout()
        {
            List<KeyboardLayout> layouts = KeyboardLayouts.ReadDesktop(_isGnome);
            return layouts[KeyboardLayouts.ActiveOf(layouts.Count, _activeLayout)];
        }

        // For a keysym KWin only marks Shift and AltGr held in its own state, which an input method can
        // lose, so KDE is sent the keys as a hand presses them.
        private void PressStroke(KeyStroke stroke)
        {
            foreach (int held in stroke.Held)
                _session.PressKey(held, true);

            _session.PressKey(stroke.Key, true);
            _session.PressKey(stroke.Key, false);

            for (int i = stroke.Held.Count - 1; i >= 0; i--)
                _session.PressKey(stroke.Held[i], false);
        }
    }
}
