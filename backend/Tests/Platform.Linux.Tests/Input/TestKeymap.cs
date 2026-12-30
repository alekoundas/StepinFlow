using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Platform.Linux.Tests.Input
{
    /// <summary>
    /// English and Greek, with a few of their keys as xkeyboard-config has them, in a keymap as GNOME
    /// and KDE send it: complete, so it compiles with no files of the system's.
    /// </summary>
    public static class TestKeymap
    {
        public const int ENGLISH = 0;
        public const int GREEK = 1;

        public const string LOCALE = "en_US.UTF-8";

        /// <summary>One no system has, so it has no rules for accents.</summary>
        public const string NO_LOCALE = "xx_XX.UTF-8";

        public const string COMPOSE_FILE = "/usr/share/X11/locale/en_US.UTF-8/Compose";

        // The keys' evdev codes, 8 below the keymap's.
        public const int ESCAPE_KEY = 1;
        public const int ONE_KEY = 2;
        public const int TWO_KEY = 3;
        public const int BACKSPACE_KEY = 14;
        public const int TAB_KEY = 15;
        public const int E_KEY = 18;
        public const int RETURN_KEY = 28;
        public const int LEFT_CTRL = 29;
        public const int SEMICOLON_KEY = 39;
        public const int LEFT_SHIFT = 42;
        public const int C_KEY = 46;
        public const int LEFT_ALT = 56;
        public const int SPACE_KEY = 57;
        public const int CAPS_LOCK = 58;
        public const int NUM_LOCK = 69;
        public const int KEYPAD_ONE = 79;
        public const int RIGHT_ALT = 100;
        public const int LEFT_WIN = 125;
        public const int COMPOSE_KEY = 127;

        public const string KEYMAP = """
            xkb_keymap {
                xkb_keycodes "test" {
                    minimum = 8;
                    maximum = 255;
                    <ESC> = 9;
                    <AE01> = 10;
                    <AE02> = 11;
                    <BKSP> = 22;
                    <TAB> = 23;
                    <AD03> = 26;
                    <RTRN> = 36;
                    <LCTL> = 37;
                    <AC10> = 47;
                    <LFSH> = 50;
                    <AB03> = 54;
                    <LALT> = 64;
                    <SPCE> = 65;
                    <CAPS> = 66;
                    <NMLK> = 77;
                    <KP1> = 87;
                    <RALT> = 108;
                    <LWIN> = 133;
                    <COMP> = 135;
                    <I255> = 255;
                };

                xkb_types "test" {
                    virtual_modifiers NumLock, LevelThree;

                    type "ONE_LEVEL" {
                        modifiers = none;
                        level_name[Level1] = "Any";
                    };

                    type "TWO_LEVEL" {
                        modifiers = Shift;
                        map[Shift] = Level2;
                        level_name[Level1] = "Base";
                        level_name[Level2] = "Shift";
                    };

                    type "ALPHABETIC" {
                        modifiers = Shift + Lock;
                        map[Shift] = Level2;
                        map[Lock] = Level2;
                        level_name[Level1] = "Base";
                        level_name[Level2] = "Caps";
                    };

                    type "FOUR_LEVEL" {
                        modifiers = Shift + LevelThree;
                        map[Shift] = Level2;
                        map[LevelThree] = Level3;
                        map[Shift + LevelThree] = Level4;
                        level_name[Level1] = "Base";
                        level_name[Level2] = "Shift";
                        level_name[Level3] = "Alt Base";
                        level_name[Level4] = "Shift Alt";
                    };

                    type "KEYPAD" {
                        modifiers = Shift + NumLock;
                        map[Shift] = Level2;
                        map[NumLock] = Level2;
                        level_name[Level1] = "Base";
                        level_name[Level2] = "Number";
                    };
                };

                xkb_compat "test" {
                    virtual_modifiers NumLock, LevelThree;

                    interpret Shift_L {
                        action = SetMods(modifiers = Shift);
                    };

                    interpret Caps_Lock {
                        action = LockMods(modifiers = Lock);
                    };

                    interpret Control_L {
                        action = SetMods(modifiers = Control);
                    };

                    interpret Alt_L {
                        action = SetMods(modifiers = Mod1);
                    };

                    interpret Alt_R {
                        action = SetMods(modifiers = Mod1);
                    };

                    interpret Num_Lock {
                        virtualModifier = NumLock;
                        action = LockMods(modifiers = NumLock);
                    };

                    interpret Super_L {
                        action = SetMods(modifiers = Mod4);
                    };

                    interpret ISO_Level3_Shift {
                        virtualModifier = LevelThree;
                        action = SetMods(modifiers = LevelThree);
                    };
                };

                xkb_symbols "test" {
                    name[Group1] = "English (US)";
                    name[Group2] = "Greek";

                    key <ESC> { [ Escape ] };
                    key <AE01> {
                        type[Group1] = "TWO_LEVEL",
                        type[Group2] = "FOUR_LEVEL",
                        symbols[Group1] = [ 1, exclam ],
                        symbols[Group2] = [ 1, exclam, U2022, onesuperior ]
                    };
                    key <AE02> {
                        type[Group1] = "FOUR_LEVEL",
                        type[Group2] = "FOUR_LEVEL",
                        symbols[Group1] = [ 2, at, twosuperior, NoSymbol ],
                        symbols[Group2] = [ 2, at, onehalf, twosuperior ]
                    };
                    key <BKSP> { [ BackSpace, BackSpace ] };
                    key <TAB> { [ Tab, ISO_Left_Tab ] };
                    key <AD03> {
                        type[Group1] = "ALPHABETIC",
                        type[Group2] = "FOUR_LEVEL",
                        symbols[Group1] = [ e, E ],
                        symbols[Group2] = [ Greek_epsilon, Greek_EPSILON, EuroSign, NoSymbol ]
                    };
                    key <RTRN> { [ Return ] };
                    key <AC10> {
                        type[Group1] = "TWO_LEVEL",
                        type[Group2] = "FOUR_LEVEL",
                        symbols[Group1] = [ semicolon, colon ],
                        symbols[Group2] = [ dead_acute, dead_diaeresis, dead_acute, dead_abovecomma ]
                    };
                    key <LFSH> { [ Shift_L ] };
                    key <AB03> {
                        type[Group1] = "ALPHABETIC",
                        type[Group2] = "FOUR_LEVEL",
                        symbols[Group1] = [ c, C ],
                        symbols[Group2] = [ Greek_psi, Greek_PSI, copyright, NoSymbol ]
                    };
                    key <SPCE> { [ space ] };
                    key <LCTL> { [ Control_L ] };
                    key <LALT> { [ Alt_L ] };
                    key <LWIN> { [ Super_L ] };
                    key <CAPS> { [ Caps_Lock ] };
                    key <NMLK> { [ Num_Lock ] };
                    key <KP1> { type = "KEYPAD", [ KP_End, KP_1 ] };
                    key <COMP> { [ Multi_key ] };
                    key <RALT> {
                        type[Group1] = "TWO_LEVEL",
                        type[Group2] = "ONE_LEVEL",
                        symbols[Group1] = [ Alt_R, Meta_R ],
                        symbols[Group2] = [ ISO_Level3_Shift ]
                    };

                    modifier_map Shift { <LFSH> };
                    modifier_map Lock { <CAPS> };
                    modifier_map Control { <LCTL> };
                    modifier_map Mod1 { <LALT> };
                    modifier_map Mod2 { <NMLK> };
                    modifier_map Mod4 { <LWIN> };
                    modifier_map Mod5 { <RALT> };
                };
            };
            """;

        public static void SkipUnlessInstalled()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux() && NativeLibrary.TryLoad("libxkbcommon.so.0", out nint _), "Only where libxkbcommon is installed, as on Linux.");
        }

        public static void SkipUnlessComposed()
        {
            Assert.SkipUnless(File.Exists(COMPOSE_FILE), "Only where the en_US.UTF-8 compose table is installed.");
        }

        /// <summary>WSLg's compositor in WSL, or the desktop the tests execute on.</summary>
        public static void SkipUnlessOnADesktop()
        {
            Assert.SkipUnless(IsCompositorThere(), "Only where a Wayland compositor is running.");
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Its socket where libwayland looks: WAYLAND_DISPLAY itself where it is a path, otherwise in
        // XDG_RUNTIME_DIR. WSL's link there to WSLg's can be broken, so it is tried.
        private static bool IsCompositorThere()
        {
            string display = Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") ?? string.Empty;
            if (display.Length == 0)
                return false;

            if (!Path.IsPathRooted(display))
                display = Path.Combine(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? string.Empty, display);

            using Socket socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                socket.Connect(new UnixDomainSocketEndPoint(display));
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }
    }
}
