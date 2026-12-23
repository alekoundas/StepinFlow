using Core.Enums;
using Core.Enums.Business;
using SharpHook.Data;

namespace Platform.Shared.Input
{
    // What the hook hears, in this application's words. The other way round, for a press, is each
    // platform project's own.
    internal static class HookEventMap
    {
        private static readonly Dictionary<KeyCode, KeyCodeEnum> KEYS = new Dictionary<KeyCode, KeyCodeEnum>
        {
            { KeyCode.VcA, KeyCodeEnum.A },
            { KeyCode.VcB, KeyCodeEnum.B },
            { KeyCode.VcC, KeyCodeEnum.C },
            { KeyCode.VcD, KeyCodeEnum.D },
            { KeyCode.VcE, KeyCodeEnum.E },
            { KeyCode.VcF, KeyCodeEnum.F },
            { KeyCode.VcG, KeyCodeEnum.G },
            { KeyCode.VcH, KeyCodeEnum.H },
            { KeyCode.VcI, KeyCodeEnum.I },
            { KeyCode.VcJ, KeyCodeEnum.J },
            { KeyCode.VcK, KeyCodeEnum.K },
            { KeyCode.VcL, KeyCodeEnum.L },
            { KeyCode.VcM, KeyCodeEnum.M },
            { KeyCode.VcN, KeyCodeEnum.N },
            { KeyCode.VcO, KeyCodeEnum.O },
            { KeyCode.VcP, KeyCodeEnum.P },
            { KeyCode.VcQ, KeyCodeEnum.Q },
            { KeyCode.VcR, KeyCodeEnum.R },
            { KeyCode.VcS, KeyCodeEnum.S },
            { KeyCode.VcT, KeyCodeEnum.T },
            { KeyCode.VcU, KeyCodeEnum.U },
            { KeyCode.VcV, KeyCodeEnum.V },
            { KeyCode.VcW, KeyCodeEnum.W },
            { KeyCode.VcX, KeyCodeEnum.X },
            { KeyCode.VcY, KeyCodeEnum.Y },
            { KeyCode.VcZ, KeyCodeEnum.Z },

            { KeyCode.Vc0, KeyCodeEnum.Num0 },
            { KeyCode.Vc1, KeyCodeEnum.Num1 },
            { KeyCode.Vc2, KeyCodeEnum.Num2 },
            { KeyCode.Vc3, KeyCodeEnum.Num3 },
            { KeyCode.Vc4, KeyCodeEnum.Num4 },
            { KeyCode.Vc5, KeyCodeEnum.Num5 },
            { KeyCode.Vc6, KeyCodeEnum.Num6 },
            { KeyCode.Vc7, KeyCodeEnum.Num7 },
            { KeyCode.Vc8, KeyCodeEnum.Num8 },
            { KeyCode.Vc9, KeyCodeEnum.Num9 },

            { KeyCode.VcNumPad0, KeyCodeEnum.Numpad0 },
            { KeyCode.VcNumPad1, KeyCodeEnum.Numpad1 },
            { KeyCode.VcNumPad2, KeyCodeEnum.Numpad2 },
            { KeyCode.VcNumPad3, KeyCodeEnum.Numpad3 },
            { KeyCode.VcNumPad4, KeyCodeEnum.Numpad4 },
            { KeyCode.VcNumPad5, KeyCodeEnum.Numpad5 },
            { KeyCode.VcNumPad6, KeyCodeEnum.Numpad6 },
            { KeyCode.VcNumPad7, KeyCodeEnum.Numpad7 },
            { KeyCode.VcNumPad8, KeyCodeEnum.Numpad8 },
            { KeyCode.VcNumPad9, KeyCodeEnum.Numpad9 },
            { KeyCode.VcNumPadEnter, KeyCodeEnum.NumpadEnter },
            { KeyCode.VcNumPadAdd, KeyCodeEnum.NumpadPlus },
            { KeyCode.VcNumPadSubtract, KeyCodeEnum.NumpadMinus },
            { KeyCode.VcNumPadMultiply, KeyCodeEnum.NumpadMultiply },
            { KeyCode.VcNumPadDivide, KeyCodeEnum.NumpadDivide },
            { KeyCode.VcNumPadDecimal, KeyCodeEnum.NumpadDecimal },

            { KeyCode.VcF1, KeyCodeEnum.F1 },
            { KeyCode.VcF2, KeyCodeEnum.F2 },
            { KeyCode.VcF3, KeyCodeEnum.F3 },
            { KeyCode.VcF4, KeyCodeEnum.F4 },
            { KeyCode.VcF5, KeyCodeEnum.F5 },
            { KeyCode.VcF6, KeyCodeEnum.F6 },
            { KeyCode.VcF7, KeyCodeEnum.F7 },
            { KeyCode.VcF8, KeyCodeEnum.F8 },
            { KeyCode.VcF9, KeyCodeEnum.F9 },
            { KeyCode.VcF10, KeyCodeEnum.F10 },
            { KeyCode.VcF11, KeyCodeEnum.F11 },
            { KeyCode.VcF12, KeyCodeEnum.F12 },
            { KeyCode.VcF13, KeyCodeEnum.F13 },
            { KeyCode.VcF14, KeyCodeEnum.F14 },
            { KeyCode.VcF15, KeyCodeEnum.F15 },
            { KeyCode.VcF16, KeyCodeEnum.F16 },
            { KeyCode.VcF17, KeyCodeEnum.F17 },
            { KeyCode.VcF18, KeyCodeEnum.F18 },
            { KeyCode.VcF19, KeyCodeEnum.F19 },
            { KeyCode.VcF20, KeyCodeEnum.F20 },
            { KeyCode.VcF21, KeyCodeEnum.F21 },
            { KeyCode.VcF22, KeyCodeEnum.F22 },
            { KeyCode.VcF23, KeyCodeEnum.F23 },
            { KeyCode.VcF24, KeyCodeEnum.F24 },

            { KeyCode.VcEnter, KeyCodeEnum.Enter },
            { KeyCode.VcEscape, KeyCodeEnum.Escape },
            { KeyCode.VcBackspace, KeyCodeEnum.Backspace },
            { KeyCode.VcTab, KeyCodeEnum.Tab },
            { KeyCode.VcSpace, KeyCodeEnum.Space },
            { KeyCode.VcDelete, KeyCodeEnum.Delete },
            { KeyCode.VcInsert, KeyCodeEnum.Insert },
            { KeyCode.VcHome, KeyCodeEnum.Home },
            { KeyCode.VcEnd, KeyCodeEnum.End },
            { KeyCode.VcPageUp, KeyCodeEnum.PageUp },
            { KeyCode.VcPageDown, KeyCodeEnum.PageDown },
            { KeyCode.VcUp, KeyCodeEnum.ArrowUp },
            { KeyCode.VcDown, KeyCodeEnum.ArrowDown },
            { KeyCode.VcLeft, KeyCodeEnum.ArrowLeft },
            { KeyCode.VcRight, KeyCodeEnum.ArrowRight },
            { KeyCode.VcPrintScreen, KeyCodeEnum.PrintScreen },
            { KeyCode.VcScrollLock, KeyCodeEnum.ScrollLock },
            { KeyCode.VcPause, KeyCodeEnum.Pause },
            { KeyCode.VcContextMenu, KeyCodeEnum.ContextMenu },
            { KeyCode.VcHelp, KeyCodeEnum.Help },

            { KeyCode.VcLeftShift, KeyCodeEnum.LeftShift },
            { KeyCode.VcRightShift, KeyCodeEnum.RightShift },
            { KeyCode.VcLeftControl, KeyCodeEnum.LeftCtrl },
            { KeyCode.VcRightControl, KeyCodeEnum.RightCtrl },
            { KeyCode.VcLeftAlt, KeyCodeEnum.LeftAlt },
            { KeyCode.VcRightAlt, KeyCodeEnum.RightAlt },
            { KeyCode.VcLeftMeta, KeyCodeEnum.LeftMeta },
            { KeyCode.VcRightMeta, KeyCodeEnum.RightMeta },
            { KeyCode.VcCapsLock, KeyCodeEnum.CapsLock },
            { KeyCode.VcNumLock, KeyCodeEnum.NumLock },

            { KeyCode.VcComma, KeyCodeEnum.Comma },
            { KeyCode.VcPeriod, KeyCodeEnum.Period },
            { KeyCode.VcSlash, KeyCodeEnum.Slash },
            { KeyCode.VcBackslash, KeyCodeEnum.Backslash },
            { KeyCode.VcSemicolon, KeyCodeEnum.Semicolon },
            { KeyCode.VcQuote, KeyCodeEnum.Quote },
            { KeyCode.VcOpenBracket, KeyCodeEnum.BracketLeft },
            { KeyCode.VcCloseBracket, KeyCodeEnum.BracketRight },
            { KeyCode.VcMinus, KeyCodeEnum.Minus },
            { KeyCode.VcEquals, KeyCodeEnum.Equal },
            { KeyCode.VcBackQuote, KeyCodeEnum.Backtick },
            { KeyCode.VcSection, KeyCodeEnum.IntlBackslash },

            { KeyCode.VcMediaPlay, KeyCodeEnum.MediaPlayPause },
            { KeyCode.VcMediaStop, KeyCodeEnum.MediaStop },
            { KeyCode.VcMediaPrevious, KeyCodeEnum.MediaPrevious },
            { KeyCode.VcMediaNext, KeyCodeEnum.MediaNext },
            { KeyCode.VcVolumeMute, KeyCodeEnum.VolumeMute },
            { KeyCode.VcVolumeDown, KeyCodeEnum.VolumeDown },
            { KeyCode.VcVolumeUp, KeyCodeEnum.VolumeUp },

            { KeyCode.VcBrowserBack, KeyCodeEnum.BrowserBack },
            { KeyCode.VcBrowserForward, KeyCodeEnum.BrowserForward },
            { KeyCode.VcBrowserRefresh, KeyCodeEnum.BrowserRefresh },
            { KeyCode.VcBrowserHome, KeyCodeEnum.BrowserHome },
            { KeyCode.VcBrowserSearch, KeyCodeEnum.BrowserSearch },
            { KeyCode.VcBrowserFavorites, KeyCodeEnum.BrowserFavorites },
            { KeyCode.VcAppMail, KeyCodeEnum.LaunchMail },
        };


        // ================================================================
        // Public methods
        // ================================================================

        // Unknown for a key StepinFlow has no name for.
        public static KeyCodeEnum Key(KeyCode code)
        {
            return KEYS.GetValueOrDefault(code, KeyCodeEnum.Unknown);
        }

        // Null for a side button, which no step presses.
        public static CursorButtonTypeEnum? Button(MouseButton button)
        {
            switch (button)
            {
                case MouseButton.Button1: return CursorButtonTypeEnum.LEFT_BUTTON;
                case MouseButton.Button2: return CursorButtonTypeEnum.RIGHT_BUTTON;
                case MouseButton.Button3: return CursorButtonTypeEnum.MIDDLE_BUTTON;
                default: return null;
            }
        }

        // SharpHook's sign: positive is up or left.
        public static CursorScrollDirectionTypeEnum ScrollDirection(int rotation, bool isHorizontal)
        {
            if (isHorizontal)
                return rotation > 0 ? CursorScrollDirectionTypeEnum.LEFT : CursorScrollDirectionTypeEnum.RIGHT;

            return rotation > 0 ? CursorScrollDirectionTypeEnum.UP : CursorScrollDirectionTypeEnum.DOWN;
        }
    }
}
