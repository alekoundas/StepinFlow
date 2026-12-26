using Core.Enums.Business;
using Core.Ports;
using Platform.Linux.Input.Models;
using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.Input
{
    /// <summary>
    /// The keyboard through the RemoteDesktop session: keys by their place, as Linux evdev codes, and
    /// typed text on the active layout, on GNOME by keysym, whose key GNOME finds there, and on KDE by
    /// the keys that type it there.
    /// </summary>
    internal sealed class KeyboardPlatform : IKeyboardPlatform
    {
        private const string NOT_TYPED = "The text could not be typed: ";

        // A program takes an accented letter ahead of the keys still in its queue, so each press of one
        // waits this long after the presses before it, as a hand would.
        private const int ACCENT_PAUSE_MS = 100;

        private readonly RemoteDesktopSession _session;
        private readonly IActiveLayout _activeLayout;
        private readonly TimeProvider _timeProvider;
        private readonly bool _isGnome = DesktopEnvironment.IsGnome();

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
            int code = EvdevMap.Key(key);
            if (code != EvdevMap.UNMAPPED)
                _session.Presses().PressKey(code, true);
        }

        public void KeyUp(KeyCodeEnum key)
        {
            int code = EvdevMap.Key(key);
            if (code != EvdevMap.UNMAPPED)
                _session.Presses().PressKey(code, false);
        }

        // A control character other than a line break, a tab or a backspace types nothing.
        public string? TypeText(string text, CancellationToken ct)
        {
            // Before the layouts are read, as a desktop StepinFlow does not drive may have none.
            PressQueue presses = _session.Presses();

            KeyboardLayout layout;
            try
            {
                // GNOME may still be switching it after a shortcut.
                if (_isGnome)
                    layout = KeyboardLayouts.ReadActiveFor(text, ReadActiveLayout, presses.WaitForAnswers, _timeProvider, ct);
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
                        presses.WaitForAnswers();
                        Thread.Sleep(ACCENT_PAUSE_MS);
                    }

                    if (_isGnome)
                    {
                        // GNOME holds the layout's Shift or AltGr for it.
                        presses.PressKeysym(keysym, true);
                        presses.PressKeysym(keysym, false);
                    }
                    else
                    {
                        PressStroke(presses, layout.Strokes[keysym]);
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
        private static void PressStroke(PressQueue presses, KeyStroke stroke)
        {
            foreach (int held in stroke.Held)
                presses.PressKey(held, true);

            presses.PressKey(stroke.Key, true);
            presses.PressKey(stroke.Key, false);

            for (int i = stroke.Held.Count - 1; i >= 0; i--)
                presses.PressKey(stroke.Held[i], false);
        }
    }
}
