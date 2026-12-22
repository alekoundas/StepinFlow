using Platform.Linux.Input;
using Platform.Linux.Models;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Platform.Linux.Tests.Input
{
    /// <summary>
    /// What each layout types, read by libxkbcommon from a keymap as GNOME and KDE send it: English and
    /// Greek, with a few of their keys as xkeyboard-config has them.
    /// </summary>
    public sealed class KeyboardLayoutsTests
    {
        private const int ENGLISH = 0;
        private const int GREEK = 1;

        private const string LOCALE = "en_US.UTF-8";
        private const string COMPOSE_FILE = "/usr/share/X11/locale/en_US.UTF-8/Compose";

        private const int RETURN = 0xff0d;
        private const int DEAD_ACUTE = 0xfe51;
        private const int GREEK_EPSILON = 0x7e5;
        private const int GREEK_PSI = 0x7f8;
        private const int EURO_SIGN = 0x20ac;

        // The keys' evdev codes, 8 below the keymap's.
        private const int ONE_KEY = 2;
        private const int E_KEY = 18;
        private const int SEMICOLON_KEY = 39;
        private const int LEFT_SHIFT = 42;
        private const int RIGHT_ALT = 100;

        // The desktop's keymap is complete, so it compiles with no files of the system's.
        private const string KEYMAP = """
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
                    <AC10> = 47;
                    <LFSH> = 50;
                    <AB03> = 54;
                    <SPCE> = 65;
                    <RALT> = 108;
                    <I255> = 255;
                };

                xkb_types "test" {
                    virtual_modifiers LevelThree;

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
                };

                xkb_compat "test" {
                    virtual_modifiers LevelThree;

                    interpret Shift_L {
                        action = SetMods(modifiers = Shift);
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
                    key <RALT> {
                        type[Group1] = "TWO_LEVEL",
                        type[Group2] = "ONE_LEVEL",
                        symbols[Group1] = [ Alt_R, Meta_R ],
                        symbols[Group2] = [ ISO_Level3_Shift ]
                    };

                    modifier_map Shift { <LFSH> };
                    modifier_map Mod5 { <RALT> };
                };
            };
            """;

        [Fact]
        public void Each_layout_is_read_with_its_name()
        {
            long began = TimeProvider.System.GetTimestamp();
            List<KeyboardLayout> layouts = Read(isGnome: true);
            TestContext.Current.TestOutputHelper?.WriteLine($"Read in {TimeProvider.System.GetElapsedTime(began).TotalMilliseconds:0} ms.");

            layouts.Select(x => x.Name).ShouldBe(["English (US)", "Greek"]);
        }

        // Not the Unicode keysym, 0x10003c8, which neither desktop finds on the Greek layout.
        [Fact]
        public void A_Greek_letter_is_typed_by_the_keysym_the_Greek_layout_has()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            layouts[GREEK].Presses['ψ'].ShouldBe([GREEK_PSI]);
            layouts[ENGLISH].Presses.ShouldNotContainKey('ψ');
        }

        // No key has έ: applications make it of the accent key and ε, as the locale's compose table says.
        [Fact]
        public void An_accented_letter_no_key_has_is_the_dead_key_and_the_letter()
        {
            Assert.SkipUnless(File.Exists(COMPOSE_FILE), "Only where the en_US.UTF-8 compose table is installed.");
            List<KeyboardLayout> layouts = Read(isGnome: true);

            layouts[GREEK].Presses['έ'].ShouldBe([DEAD_ACUTE, GREEK_EPSILON]);
            KeyboardLayouts.Untypable("é", layouts).ShouldBe(["é"]);
        }

        // GNOME holds the layout's own Shift or AltGr, and presses a key alone for AltGr with Shift.
        [Fact]
        public void GNOME_reaches_Shift_and_AltGr_but_not_both()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            layouts[ENGLISH].Presses['!'].ShouldBe([0x21]);
            layouts[GREEK].Presses['•'].ShouldBe([0x1002022]);
            layouts[GREEK].Presses.ShouldNotContainKey('¹');
        }

        // English has no AltGr key here, so GNOME has nothing to hold for ², and Greek has it above AltGr.
        [Fact]
        public void GNOME_reaches_no_AltGr_character_on_a_layout_without_AltGr()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            layouts[ENGLISH].Presses.ShouldNotContainKey('²');
            layouts[GREEK].Presses['½'].ShouldBe([0xbd]);
            KeyboardLayouts.Untypable("²", layouts).ShouldBe(["²"]);
        }

        [Fact]
        public void GNOME_is_sent_keysyms_and_finds_their_keys_itself()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            layouts.ShouldAllBe(x => x.Strokes.Count == 0);
        }

        // KWin marks Shift held for a keysym without pressing it, so on KDE StepinFlow presses the keys.
        [Fact]
        public void KDE_types_a_capital_by_its_key_with_the_layouts_Shift_held()
        {
            List<KeyboardLayout> layouts = Read(isGnome: false);

            layouts[ENGLISH].Presses['E'].ShouldBe([0x45]);
            layouts[ENGLISH].Strokes[0x45].Key.ShouldBe(E_KEY);
            layouts[ENGLISH].Strokes[0x45].Held.ShouldBe([LEFT_SHIFT]);
            layouts[ENGLISH].Strokes[0x65].Held.ShouldBeEmpty();
        }

        // Greek's AltGr is the right Alt, and with Shift it reaches the fourth level.
        [Fact]
        public void KDE_holds_the_layouts_AltGr_and_then_Shift_with_it_for_the_levels_above()
        {
            List<KeyboardLayout> layouts = Read(isGnome: false);

            layouts[GREEK].Strokes[EURO_SIGN].Key.ShouldBe(E_KEY);
            layouts[GREEK].Strokes[EURO_SIGN].Held.ShouldBe([RIGHT_ALT]);
            layouts[GREEK].Strokes[0xb9].Key.ShouldBe(ONE_KEY);
            layouts[GREEK].Strokes[0xb9].Held.ShouldBe([LEFT_SHIFT, RIGHT_ALT]);
        }

        // English has no AltGr key here, so its ² is out of reach, and Greek types one with Shift and AltGr.
        [Fact]
        public void KDE_reaches_what_the_layouts_own_Shift_and_AltGr_reach()
        {
            List<KeyboardLayout> layouts = Read(isGnome: false);

            layouts[ENGLISH].Presses.ShouldNotContainKey('²');
            layouts[GREEK].Presses['²'].ShouldBe([0xb2]);
            KeyboardLayouts.Untypable("²", layouts).ShouldBeEmpty();
        }

        [Fact]
        public void KDE_presses_the_dead_key_and_the_letter_by_their_keys()
        {
            Assert.SkipUnless(File.Exists(COMPOSE_FILE), "Only where the en_US.UTF-8 compose table is installed.");
            List<KeyboardLayout> layouts = Read(isGnome: false);

            layouts[GREEK].Presses['έ'].ShouldBe([DEAD_ACUTE, GREEK_EPSILON]);
            layouts[GREEK].Strokes[DEAD_ACUTE].Key.ShouldBe(SEMICOLON_KEY);
            layouts[GREEK].Strokes[GREEK_EPSILON].Key.ShouldBe(E_KEY);
            layouts[GREEK].Strokes[GREEK_EPSILON].Held.ShouldBeEmpty();
        }

        [Fact]
        public void Keys_every_layout_shares_type_alike_and_letters_do_not()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            KeyboardLayouts.IsTypedAlike("12 \n\t\b", layouts).ShouldBeTrue();
            KeyboardLayouts.IsTypedAlike("1e", layouts).ShouldBeFalse();
        }

        [Fact]
        public void A_line_break_is_Return_and_another_control_character_types_nothing()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            KeyboardLayouts.Stretches("e\n\u0007c", layouts, ENGLISH).ShouldHaveSingleItem().Keysyms.ShouldBe([0x65, RETURN, 0x63]);
        }

        [Fact]
        public void Each_character_no_layout_has_is_named_once()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            KeyboardLayouts.Untypable("ψ😀e😀", layouts).ShouldBe(["😀"]);
        }

        [Fact]
        public void The_active_layout_types_what_it_has_and_another_the_rest()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            List<TypedStretch> stretches = KeyboardLayouts.Stretches("ec ψψ", layouts, ENGLISH);

            stretches.Select(x => x.Layout).ShouldBe([ENGLISH, GREEK]);
            stretches[0].Keysyms.ShouldBe([0x65, 0x63, 0x20]);
            stretches[1].Keysyms.ShouldBe([GREEK_PSI, GREEK_PSI]);
        }

        // From Greek, e is on English, and so is the space after it: one switch, not two.
        [Fact]
        public void A_switch_goes_to_the_layout_that_types_the_most_of_what_follows()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            List<TypedStretch> stretches = KeyboardLayouts.Stretches("ψ e ψ", layouts, GREEK);

            stretches.Select(x => x.Layout).ShouldBe([GREEK, ENGLISH, GREEK]);
            stretches[1].Keysyms.ShouldBe([0x65, 0x20]);
        }

        [Fact]
        public void A_keymap_libxkbcommon_cannot_read_is_said_so()
        {
            SkipUnlessInstalled();

            Should.Throw<InvalidOperationException>(() => KeyboardLayouts.Read("no keymap", isGnome: true, LOCALE)).Message.ShouldBe("the desktop's keymap could not be read.");
        }

        // WSLg's compositor in WSL, or the desktop the tests execute on.
        [Fact]
        public void The_compositors_own_keymap_is_read()
        {
            SkipUnlessInstalled();
            Assert.SkipUnless(IsCompositorThere(), "Only where a Wayland compositor is running.");

            long began = TimeProvider.System.GetTimestamp();
            List<KeyboardLayout> layouts = KeyboardLayouts.ReadDesktop(isGnome: false);
            TestContext.Current.TestOutputHelper?.WriteLine($"Read {layouts.Count} layouts in {TimeProvider.System.GetElapsedTime(began).TotalMilliseconds:0} ms.");

            layouts.ShouldNotBeEmpty();
            layouts.ShouldAllBe(x => x.Presses.ContainsKey(' '));
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static List<KeyboardLayout> Read(bool isGnome)
        {
            SkipUnlessInstalled();
            return KeyboardLayouts.Read(KEYMAP, isGnome, LOCALE);
        }

        private static void SkipUnlessInstalled()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux() && NativeLibrary.TryLoad("libxkbcommon.so.0", out nint _), "Only where libxkbcommon is installed, as on Linux.");
        }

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
