using Microsoft.Extensions.Time.Testing;
using Platform.Linux.Input;
using Platform.Linux.Input.Models;
using Platform.Linux.Tests.Native;
using Platform.Linux.Tests.Wayland;
using static Platform.Linux.Tests.Input.TestKeymap;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.Input
{
    /// <summary>
    /// What each layout types, read by libxkbcommon from the test's keymap.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class KeyboardLayoutsTests : IDisposable
    {
        private const int RETURN = 0xff0d;
        private const int DEAD_ACUTE = 0xfe51;
        private const int GREEK_EPSILON = 0x7e5;
        private const int GREEK_PSI = 0x7f8;
        private const int EURO_SIGN = 0x20ac;

        private readonly TestEnvironment _environment = new TestEnvironment();

        public void Dispose()
        {
            _environment.Dispose();
        }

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
            SkipUnlessComposed();
            List<KeyboardLayout> layouts = Read(isGnome: true);

            layouts[GREEK].Presses['έ'].ShouldBe([DEAD_ACUTE, GREEK_EPSILON]);
            layouts[GREEK].Presses.ShouldNotContainKey('é');
        }

        [Fact]
        public void In_a_locale_without_accents_a_layout_types_what_its_keys_have()
        {
            SkipUnlessInstalled();

            List<KeyboardLayout> layouts = KeyboardLayouts.Read(KEYMAP, isGnome: true, NO_LOCALE);

            layouts[GREEK].Presses['ε'].ShouldBe([GREEK_EPSILON]);
            layouts[GREEK].Presses.ShouldNotContainKey('έ');
        }

        // As from the person's own ~/.XCompose: one that makes a whole word, one of a letter alone, and one
        // with the accent after its letter.
        [Theory]
        [InlineData("<dead_acute> <Greek_psi> : \"ωχ\"")]
        [InlineData("<Greek_psi> : \"ω\"")]
        [InlineData("<Greek_psi> <dead_acute> : \"ω\"")]
        public void Another_rule_than_an_accent_and_its_letter_types_no_character(string rule)
        {
            SkipUnlessInstalled();
            string rules = Path.GetTempFileName();
            File.WriteAllText(rules, "<dead_acute> <Greek_epsilon> : \"έ\"\n" + rule + "\n");
            _environment.Set("XCOMPOSEFILE", rules);

            KeyboardLayout greek = KeyboardLayouts.Read(KEYMAP, isGnome: true, LOCALE)[GREEK];
            File.Delete(rules);

            greek.Presses['έ'].ShouldBe([DEAD_ACUTE, GREEK_EPSILON]);
            greek.Presses.ShouldNotContainKey('ω');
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
            layouts[GREEK].Presses.ShouldNotContainKey('²');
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
        }

        [Fact]
        public void KDE_presses_the_dead_key_and_the_letter_by_their_keys()
        {
            SkipUnlessComposed();
            List<KeyboardLayout> layouts = Read(isGnome: false);

            layouts[GREEK].Presses['έ'].ShouldBe([DEAD_ACUTE, GREEK_EPSILON]);
            layouts[GREEK].Strokes[DEAD_ACUTE].Key.ShouldBe(SEMICOLON_KEY);
            layouts[GREEK].Strokes[GREEK_EPSILON].Key.ShouldBe(E_KEY);
            layouts[GREEK].Strokes[GREEK_EPSILON].Held.ShouldBeEmpty();
        }

        [Fact]
        public void A_text_is_typed_a_character_at_a_time_an_accent_and_its_letter_together()
        {
            SkipUnlessComposed();
            List<KeyboardLayout> layouts = Read(isGnome: true);

            List<List<int>> presses = KeyboardLayouts.Presses("ψ έ", layouts[GREEK]);

            presses.Count.ShouldBe(3);
            presses[0].ShouldBe([GREEK_PSI]);
            presses[1].ShouldBe([0x20]);
            presses[2].ShouldBe([DEAD_ACUTE, GREEK_EPSILON]);
        }

        [Fact]
        public void A_line_break_is_Return_and_another_control_character_types_nothing()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            KeyboardLayouts.Presses("e\n\u0007c", layouts[ENGLISH]).SelectMany(x => x).ShouldBe([0x65, RETURN, 0x63]);
        }

        // Greek types ψ, but only the layout asked about counts.
        [Fact]
        public void Each_character_the_layout_lacks_is_named_once()
        {
            List<KeyboardLayout> layouts = Read(isGnome: true);

            KeyboardLayouts.Untypable("ψ😀e😀ψ", layouts[ENGLISH]).ShouldBe(["ψ", "😀"]);
            KeyboardLayouts.Untypable("ψ1 \n\t\b", layouts[GREEK]).ShouldBeEmpty();
        }

        // GNOME switches it a moment after the shortcut's keys.
        [Fact]
        public void A_layout_that_lacks_the_text_is_read_again_until_the_switch_is_through()
        {
            KeyboardLayout english = new KeyboardLayout { Name = "English (US)" };
            KeyboardLayout greek = new KeyboardLayout { Name = "Greek", Presses = { ['ψ'] = [GREEK_PSI] } };
            Queue<KeyboardLayout> active = new Queue<KeyboardLayout>([english, english, greek]);

            KeyboardLayouts.ReadActiveFor("ψ", active.Dequeue, () => { }, new FakeTimeProvider(), Ct).ShouldBe(greek);

            active.ShouldBeEmpty();
        }

        // Behind a long text the shortcut's keys go out only seconds later.
        [Fact]
        public void The_second_counts_from_when_the_presses_before_the_text_are_sent()
        {
            FakeTimeProvider clock = new FakeTimeProvider();
            KeyboardLayout english = new KeyboardLayout { Name = "English (US)" };
            KeyboardLayout greek = new KeyboardLayout { Name = "Greek", Presses = { ['ψ'] = [GREEK_PSI] } };
            Queue<KeyboardLayout> active = new Queue<KeyboardLayout>([english, english, greek]);
            List<string> done = new List<string>();

            KeyboardLayouts.ReadActiveFor("ψ", () =>
            {
                done.Add("read");
                return active.Dequeue();
            }, () =>
            {
                done.Add("waited");
                clock.Advance(TimeSpan.FromSeconds(5));
            }, clock, Ct).ShouldBe(greek);

            done.ShouldBe(["read", "waited", "read", "read"]);
        }

        [Fact]
        public void A_layout_that_has_the_text_is_read_once_and_nothing_waited_for()
        {
            KeyboardLayout greek = new KeyboardLayout { Name = "Greek", Presses = { ['ψ'] = [GREEK_PSI] } };
            Queue<KeyboardLayout> active = new Queue<KeyboardLayout>([greek, greek]);

            KeyboardLayouts.ReadActiveFor("ψ", active.Dequeue, () => Assert.Fail("It waited for the presses."), new FakeTimeProvider(), Ct).ShouldBe(greek);

            active.Count.ShouldBe(1);
        }

        [Fact]
        public void After_a_second_the_layout_is_the_one_there_is()
        {
            FakeTimeProvider clock = new FakeTimeProvider();
            KeyboardLayout english = new KeyboardLayout { Name = "English (US)" };
            int reads = 0;

            KeyboardLayout layout = KeyboardLayouts.ReadActiveFor("ψ", () =>
            {
                reads++;
                clock.Advance(TimeSpan.FromSeconds(0.4));
                return english;
            }, () => { }, clock, Ct);

            layout.ShouldBe(english);
            reads.ShouldBe(4);
        }

        [Fact]
        public void A_stop_does_not_wait_for_the_switch()
        {
            KeyboardLayout english = new KeyboardLayout { Name = "English (US)" };
            Queue<KeyboardLayout> active = new Queue<KeyboardLayout>([english, english]);

            KeyboardLayouts.ReadActiveFor("ψ", active.Dequeue, () => { }, new FakeTimeProvider(), new CancellationToken(canceled: true));

            active.Count.ShouldBe(1);
        }

        [Fact]
        public void A_keymap_libxkbcommon_cannot_read_is_said_so()
        {
            SkipUnlessInstalled();

            Should.Throw<InvalidOperationException>(() => KeyboardLayouts.Read("no keymap", isGnome: true, LOCALE)).Message.ShouldBe("the desktop's keymap could not be read.");
        }

        // KWin does not say which is in use where there is one.
        [Fact]
        public void The_only_layout_is_the_active_one_without_asking()
        {
            FakeActiveLayout active = new FakeActiveLayout { WhyNot = "the desktop did not say." };

            KeyboardLayouts.ActiveOf(1, active).ShouldBe(0);
            active.Reads.ShouldBe(0);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void Of_several_the_active_one_is_the_one_the_desktop_says(int layout)
        {
            KeyboardLayouts.ActiveOf(2, new FakeActiveLayout { Layout = layout }).ShouldBe(layout);
        }

        // As one added in the settings since the keymap was read.
        [Fact]
        public void One_that_is_not_in_the_keymap_is_told()
        {
            FakeActiveLayout active = new FakeActiveLayout { Layout = 2 };

            Should.Throw<InvalidOperationException>(() => KeyboardLayouts.ActiveOf(2, active)).Message.ShouldBe("the active keyboard layout is not in the desktop's keymap.");
        }

        [Theory]
        [InlineData("el_GR.UTF-8", "de_DE.UTF-8", "en_US.UTF-8", "el_GR.UTF-8")]
        [InlineData(null, "de_DE.UTF-8", "en_US.UTF-8", "de_DE.UTF-8")]
        [InlineData("", "", "en_US.UTF-8", "en_US.UTF-8")]
        [InlineData(null, null, null, "C")]
        public void Accents_follow_the_locale_that_applications_take(string? all, string? type, string? language, string expected)
        {
            _environment.Set("LC_ALL", all);
            _environment.Set("LC_CTYPE", type);
            _environment.Set("LANG", language);

            KeyboardLayouts.ComposeLocale().ShouldBe(expected);
        }

        [Fact]
        public async Task The_desktops_layouts_are_those_of_its_keymap()
        {
            SkipUnlessInstalled();
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;

            KeyboardLayouts.ReadDesktop(isGnome: false).Select(x => x.Name).ShouldBe(["English (US)", "Greek"]);
        }

        // They are read anew for each text a flow types, and each leaves 5 KB at least if anything of it is kept.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Reading_them_over_and_over_keeps_no_memory(bool isGnome)
        {
            SkipUnlessInstalled();
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;

            NativeHeap.GrowthOver(50, () => KeyboardLayouts.ReadDesktop(isGnome)).ShouldBeLessThan(125_000);
        }

        [Fact]
        public async Task A_desktop_that_gives_no_keymap_says_why()
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);

            Should.Throw<InvalidOperationException>(() => KeyboardLayouts.ReadKeymap()).Message.ShouldBe("the desktop gave no keymap.");
        }

        [Fact]
        public void The_compositors_own_keymap_is_read()
        {
            SkipUnlessInstalled();
            SkipUnlessOnADesktop();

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
    }
}
