using Core.Enums;
using Core.Enums.Business;
using System.Text;

namespace Platform.Linux.Input
{
    /// <summary>
    /// This application's keys and buttons in the codes the RemoteDesktop session takes: Linux evdev
    /// codes for keys and buttons, which name a key by its place and so work under any layout, and
    /// X keysyms for typed text, which the desktop looks up on the active layout.
    /// </summary>
    public static class LinuxInputMap
    {
        /// <summary>KEY_RESERVED: what nothing can press.</summary>
        public const int UNMAPPED = 0;

        private const int BTN_LEFT = 0x110;
        private const int BTN_RIGHT = 0x111;
        private const int BTN_MIDDLE = 0x112;

        private const int XK_BACKSPACE = 0xff08;
        private const int XK_TAB = 0xff09;
        private const int XK_RETURN = 0xff0d;

        // Keysyms past Latin-1 are the code point with this added.
        private const int UNICODE_KEYSYM = 0x01000000;

        public static int Button(CursorButtonTypeEnum button)
        {
            switch (button)
            {
                case CursorButtonTypeEnum.RIGHT_BUTTON: return BTN_RIGHT;
                case CursorButtonTypeEnum.MIDDLE_BUTTON: return BTN_MIDDLE;
                default: return BTN_LEFT;
            }
        }

        /// <summary>The key's evdev code, from linux/input-event-codes.h; UNMAPPED for Unknown.</summary>
        public static int Key(KeyCodeEnum key)
        {
            switch (key)
            {
                case KeyCodeEnum.A: return 30;
                case KeyCodeEnum.B: return 48;
                case KeyCodeEnum.C: return 46;
                case KeyCodeEnum.D: return 32;
                case KeyCodeEnum.E: return 18;
                case KeyCodeEnum.F: return 33;
                case KeyCodeEnum.G: return 34;
                case KeyCodeEnum.H: return 35;
                case KeyCodeEnum.I: return 23;
                case KeyCodeEnum.J: return 36;
                case KeyCodeEnum.K: return 37;
                case KeyCodeEnum.L: return 38;
                case KeyCodeEnum.M: return 50;
                case KeyCodeEnum.N: return 49;
                case KeyCodeEnum.O: return 24;
                case KeyCodeEnum.P: return 25;
                case KeyCodeEnum.Q: return 16;
                case KeyCodeEnum.R: return 19;
                case KeyCodeEnum.S: return 31;
                case KeyCodeEnum.T: return 20;
                case KeyCodeEnum.U: return 22;
                case KeyCodeEnum.V: return 47;
                case KeyCodeEnum.W: return 17;
                case KeyCodeEnum.X: return 45;
                case KeyCodeEnum.Y: return 21;
                case KeyCodeEnum.Z: return 44;

                case KeyCodeEnum.Num1: return 2;
                case KeyCodeEnum.Num2: return 3;
                case KeyCodeEnum.Num3: return 4;
                case KeyCodeEnum.Num4: return 5;
                case KeyCodeEnum.Num5: return 6;
                case KeyCodeEnum.Num6: return 7;
                case KeyCodeEnum.Num7: return 8;
                case KeyCodeEnum.Num8: return 9;
                case KeyCodeEnum.Num9: return 10;
                case KeyCodeEnum.Num0: return 11;

                case KeyCodeEnum.Numpad7: return 71;
                case KeyCodeEnum.Numpad8: return 72;
                case KeyCodeEnum.Numpad9: return 73;
                case KeyCodeEnum.Numpad4: return 75;
                case KeyCodeEnum.Numpad5: return 76;
                case KeyCodeEnum.Numpad6: return 77;
                case KeyCodeEnum.Numpad1: return 79;
                case KeyCodeEnum.Numpad2: return 80;
                case KeyCodeEnum.Numpad3: return 81;
                case KeyCodeEnum.Numpad0: return 82;
                case KeyCodeEnum.NumpadEnter: return 96;
                case KeyCodeEnum.NumpadPlus: return 78;
                case KeyCodeEnum.NumpadMinus: return 74;
                case KeyCodeEnum.NumpadMultiply: return 55;
                case KeyCodeEnum.NumpadDivide: return 98;
                case KeyCodeEnum.NumpadDecimal: return 83;

                case KeyCodeEnum.F1: return 59;
                case KeyCodeEnum.F2: return 60;
                case KeyCodeEnum.F3: return 61;
                case KeyCodeEnum.F4: return 62;
                case KeyCodeEnum.F5: return 63;
                case KeyCodeEnum.F6: return 64;
                case KeyCodeEnum.F7: return 65;
                case KeyCodeEnum.F8: return 66;
                case KeyCodeEnum.F9: return 67;
                case KeyCodeEnum.F10: return 68;
                case KeyCodeEnum.F11: return 87;
                case KeyCodeEnum.F12: return 88;
                case KeyCodeEnum.F13: return 183;
                case KeyCodeEnum.F14: return 184;
                case KeyCodeEnum.F15: return 185;
                case KeyCodeEnum.F16: return 186;
                case KeyCodeEnum.F17: return 187;
                case KeyCodeEnum.F18: return 188;
                case KeyCodeEnum.F19: return 189;
                case KeyCodeEnum.F20: return 190;
                case KeyCodeEnum.F21: return 191;
                case KeyCodeEnum.F22: return 192;
                case KeyCodeEnum.F23: return 193;
                case KeyCodeEnum.F24: return 194;

                case KeyCodeEnum.Enter: return 28;
                case KeyCodeEnum.Escape: return 1;
                case KeyCodeEnum.Backspace: return 14;
                case KeyCodeEnum.Tab: return 15;
                case KeyCodeEnum.Space: return 57;
                case KeyCodeEnum.Delete: return 111;
                case KeyCodeEnum.Insert: return 110;
                case KeyCodeEnum.Home: return 102;
                case KeyCodeEnum.End: return 107;
                case KeyCodeEnum.PageUp: return 104;
                case KeyCodeEnum.PageDown: return 109;
                case KeyCodeEnum.ArrowUp: return 103;
                case KeyCodeEnum.ArrowDown: return 108;
                case KeyCodeEnum.ArrowLeft: return 105;
                case KeyCodeEnum.ArrowRight: return 106;
                case KeyCodeEnum.PrintScreen: return 99;
                case KeyCodeEnum.ScrollLock: return 70;
                case KeyCodeEnum.Pause: return 119;
                case KeyCodeEnum.ContextMenu: return 127;
                case KeyCodeEnum.Help: return 138;

                case KeyCodeEnum.LeftShift: return 42;
                case KeyCodeEnum.RightShift: return 54;
                case KeyCodeEnum.LeftCtrl: return 29;
                case KeyCodeEnum.RightCtrl: return 97;
                case KeyCodeEnum.LeftAlt: return 56;
                case KeyCodeEnum.RightAlt: return 100;
                case KeyCodeEnum.LeftMeta: return 125;
                case KeyCodeEnum.RightMeta: return 126;
                case KeyCodeEnum.CapsLock: return 58;
                case KeyCodeEnum.NumLock: return 69;

                case KeyCodeEnum.Comma: return 51;
                case KeyCodeEnum.Period: return 52;
                case KeyCodeEnum.Slash: return 53;
                case KeyCodeEnum.Backslash: return 43;
                case KeyCodeEnum.Semicolon: return 39;
                case KeyCodeEnum.Quote: return 40;
                case KeyCodeEnum.BracketLeft: return 26;
                case KeyCodeEnum.BracketRight: return 27;
                case KeyCodeEnum.Minus: return 12;
                case KeyCodeEnum.Equal: return 13;
                case KeyCodeEnum.Backtick: return 41;
                case KeyCodeEnum.IntlBackslash: return 86;

                case KeyCodeEnum.MediaPlayPause: return 164;
                case KeyCodeEnum.MediaStop: return 166;
                case KeyCodeEnum.MediaPrevious: return 165;
                case KeyCodeEnum.MediaNext: return 163;
                case KeyCodeEnum.VolumeMute: return 113;
                case KeyCodeEnum.VolumeDown: return 114;
                case KeyCodeEnum.VolumeUp: return 115;

                case KeyCodeEnum.BrowserBack: return 158;
                case KeyCodeEnum.BrowserForward: return 159;
                case KeyCodeEnum.BrowserRefresh: return 173;
                case KeyCodeEnum.BrowserHome: return 172;
                case KeyCodeEnum.BrowserSearch: return 217;
                case KeyCodeEnum.BrowserFavorites: return 156;
                case KeyCodeEnum.LaunchMail: return 155;

                default: return UNMAPPED;
            }
        }

        /// <summary>
        /// The keysym that types a character: Latin-1 is its own code point, the rest of Unicode the
        /// code point plus 0x01000000. A line break is Return. UNMAPPED for other control characters.
        /// </summary>
        public static int Keysym(Rune character)
        {
            switch (character.Value)
            {
                case '\n':
                case '\r':
                    return XK_RETURN;
                case '\t':
                    return XK_TAB;
                case '\b':
                    return XK_BACKSPACE;
                default:
                    break;
            }

            if (Rune.IsControl(character))
                return UNMAPPED;

            if (character.Value <= 0xff)
                return character.Value;

            return UNICODE_KEYSYM + character.Value;
        }
    }
}
