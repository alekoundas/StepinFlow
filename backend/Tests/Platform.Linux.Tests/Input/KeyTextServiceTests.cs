using Platform.Linux.Input;
using Platform.Linux.Tests.Native;
using System.Text;
using static Platform.Linux.Tests.Input.TestKeymap;

namespace Platform.Linux.Tests.Input
{
    /// <summary>
    /// What each key typed, by the test's keymap: letters, accents and AltGr on the layout in use, and
    /// the locks as a keyboard's lights tell them.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class KeyTextServiceTests : IDisposable
    {
        private const string CAPS_LIGHT = "input5::capslock";
        private const string NUM_LIGHT = "input5::numlock";
        private const string NOT_SAID = "the desktop did not say.";

        private readonly string _folder;
        private readonly FakeActiveLayout _active = new FakeActiveLayout();
        private readonly KeyTextService _keys;

        private string _keymap = KEYMAP;

        public KeyTextServiceTests()
        {
            SkipUnlessInstalled();

            // Links to folders elsewhere, as /sys/class/leds has them.
            _folder = Directory.CreateTempSubdirectory("stepinflow-lights-").FullName;
            string lights = Directory.CreateDirectory(Path.Combine(_folder, "class")).FullName;
            foreach (string light in new string[] { CAPS_LIGHT, NUM_LIGHT, "input5::scrolllock" })
            {
                string device = Directory.CreateDirectory(Path.Combine(_folder, light)).FullName;
                Directory.CreateSymbolicLink(Path.Combine(lights, light), device);
                Light(light, isOn: false);
            }

            _keys = new KeyTextService(_active, () => _keymap, LOCALE, lights);
        }

        public void Dispose()
        {
            _keys.Dispose();
            Directory.Delete(_folder, recursive: true);
        }

        [Fact]
        public void A_letter_is_the_one_the_layout_in_use_has()
        {
            Start();
            Type(E_KEY, C_KEY).ShouldBe("ec");

            _active.Layout = GREEK;
            _keys.Click();

            Type(E_KEY, C_KEY).ShouldBe("εψ");
        }

        [Theory]
        [InlineData(RETURN_KEY)]
        [InlineData(BACKSPACE_KEY)]
        [InlineData(TAB_KEY)]
        [InlineData(ESCAPE_KEY)]
        [InlineData(LEFT_SHIFT)]
        public void A_key_that_types_no_text_says_so(int key)
        {
            Start();

            _keys.Press(key).ShouldBeNull();
        }

        // English has no AltGr key, so its right Alt opens menus like the left one.
        [Theory]
        [InlineData(LEFT_CTRL)]
        [InlineData(LEFT_ALT)]
        [InlineData(RIGHT_ALT)]
        [InlineData(LEFT_WIN)]
        public void A_letter_under_Ctrl_Alt_or_Win_types_nothing(int held)
        {
            Start();

            _keys.Press(held).ShouldBeNull();
            _keys.Press(E_KEY).ShouldBeNull();
            _keys.Release(E_KEY);
            _keys.Release(held);

            Type(E_KEY).ShouldBe("e");
        }

        [Fact]
        public void Shift_or_Caps_Lock_raises_a_letter_and_both_together_do_not()
        {
            Start();

            _keys.Press(LEFT_SHIFT);
            Type(E_KEY, ONE_KEY).ShouldBe("E!");
            _keys.Release(LEFT_SHIFT);

            Lock(CAPS_LOCK, CAPS_LIGHT);
            Type(E_KEY, ONE_KEY).ShouldBe("E1");

            _keys.Press(LEFT_SHIFT);
            Type(E_KEY).ShouldBe("e");
        }

        [Fact]
        public void A_lock_on_before_the_recording_counts()
        {
            Light(CAPS_LIGHT, isOn: true);
            _active.Layout = GREEK;
            Start();

            Type(E_KEY).ShouldBe("Ε");
        }

        // Without it the same key is End.
        [Fact]
        public void The_keypad_types_digits_with_Num_Lock_on()
        {
            Start();

            _keys.Press(KEYPAD_ONE).ShouldBeNull();
            _keys.Release(KEYPAD_ONE);

            Lock(NUM_LOCK, NUM_LIGHT);
            Type(KEYPAD_ONE).ShouldBe("1");
        }

        [Fact]
        public void A_keyboard_with_no_lights_types_with_no_lock()
        {
            using KeyTextService keys = new KeyTextService(_active, () => _keymap, LOCALE, Path.Combine(_folder, "missing"));
            keys.Start().ShouldBeNull();

            keys.Press(E_KEY).ShouldBe("e");
        }

        [Fact]
        public void An_accent_key_types_with_the_letter_after_it()
        {
            SkipUnlessComposed();
            _active.Layout = GREEK;
            Start();

            _keys.Press(SEMICOLON_KEY).ShouldBe("");
            _keys.Release(SEMICOLON_KEY);

            Type(E_KEY, E_KEY).ShouldBe("έε");
        }

        [Fact]
        public void A_letter_that_takes_no_accent_types_its_own()
        {
            SkipUnlessComposed();
            _active.Layout = GREEK;
            Start();

            Type(SEMICOLON_KEY, C_KEY, E_KEY).ShouldBe("ψε");
        }

        [Fact]
        public void In_a_locale_without_accents_every_letter_types_its_own()
        {
            using KeyTextService keys = new KeyTextService(_active, () => _keymap, NO_LOCALE, _folder);
            _active.Layout = GREEK;
            keys.Start().ShouldBeNull();

            keys.Press(SEMICOLON_KEY).ShouldBeNull();
            keys.Release(SEMICOLON_KEY);
            keys.Press(E_KEY).ShouldBe("ε");
        }

        // The click may have gone to another field, which never saw the accent.
        [Fact]
        public void A_click_forgets_an_accent()
        {
            SkipUnlessComposed();
            _active.Layout = GREEK;
            Start();

            _keys.Press(SEMICOLON_KEY);
            _keys.Release(SEMICOLON_KEY);
            _keys.Click();

            Type(E_KEY).ShouldBe("ε");
        }

        // The key a person chose for it in the desktop's settings, here Menu.
        [Fact]
        public void The_Compose_key_types_with_the_keys_after_it()
        {
            SkipUnlessComposed();
            Start();

            _keys.Press(COMPOSE_KEY).ShouldBe("");
            _keys.Release(COMPOSE_KEY);

            Type(ONE_KEY, TWO_KEY, E_KEY).ShouldBe("½e");
        }

        [Fact]
        public void AltGr_types_nothing_itself_and_a_key_with_it_the_character_above()
        {
            _active.Layout = GREEK;
            Start();

            _keys.Press(RIGHT_ALT).ShouldBe("");
            Type(E_KEY).ShouldBe("€");

            _keys.Press(LEFT_SHIFT).ShouldBeNull();
            Type(ONE_KEY).ShouldBe("¹");

            _keys.Release(LEFT_SHIFT);
            _keys.Release(RIGHT_ALT);
            Type(E_KEY).ShouldBe("ε");
        }

        [Fact]
        public void A_layout_switched_with_keys_counts_from_the_next_key()
        {
            Start();
            Type(E_KEY).ShouldBe("e");

            _keys.Press(LEFT_WIN);
            _keys.Press(SPACE_KEY).ShouldBeNull();
            _active.Layout = GREEK;
            _keys.Release(SPACE_KEY);
            _keys.Release(LEFT_WIN);

            Type(E_KEY).ShouldBe("ε");
        }

        // GNOME is asked by starting a program, so not at every letter.
        [Fact]
        public void The_layout_is_asked_again_only_after_a_click_or_a_key_that_types_nothing()
        {
            Start();
            Type(E_KEY, C_KEY, ONE_KEY);
            _active.Reads.ShouldBe(1);

            _keys.Click();
            Type(E_KEY, C_KEY);
            _active.Reads.ShouldBe(2);

            Type(RETURN_KEY, E_KEY, C_KEY);
            _active.Reads.ShouldBe(3);
        }

        [Fact]
        public void A_keymap_changed_in_the_settings_counts_from_the_next_click()
        {
            Start();
            Type(E_KEY).ShouldBe("e");

            _keymap = KEYMAP.Replace("[ e, E ]", "[ c, C ]", StringComparison.Ordinal);
            _keys.Click();

            Type(E_KEY).ShouldBe("c");
        }

        [Fact]
        public void A_start_is_refused_with_why_where_the_layout_is_not_told()
        {
            _active.WhyNot = NOT_SAID;

            _keys.Start().ShouldBe("What you type cannot be recorded: the desktop did not say.");
            _keys.Press(E_KEY).ShouldBeNull();
        }

        [Fact]
        public void A_start_is_refused_with_why_where_the_keymap_cannot_be_read()
        {
            _keymap = "no keymap";

            _keys.Start().ShouldBe("What you type cannot be recorded: the desktop's keymap could not be read.");
        }

        [Fact]
        public void A_layout_not_told_during_a_recording_leaves_the_one_before()
        {
            _active.Layout = GREEK;
            Start();

            _active.WhyNot = NOT_SAID;
            _keys.Click();
            Type(E_KEY, C_KEY).ShouldBe("εψ");

            _active.WhyNot = null;
            _active.Layout = ENGLISH;
            _keys.Click();
            Type(E_KEY).ShouldBe("e");
        }

        [Fact]
        public void Outside_a_recording_nothing_is_typed()
        {
            _keys.Press(E_KEY).ShouldBeNull();

            Start();
            Type(E_KEY).ShouldBe("e");
            _keys.Stop();

            _keys.Press(E_KEY).ShouldBeNull();
        }

        // The Ctrl let go after the stop is never heard, and must not make a shortcut of the next recording's letters.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_key_held_as_a_recording_ends_is_up_in_the_next(bool isStopped)
        {
            Start();
            _keys.Press(LEFT_CTRL);
            if (isStopped)
                _keys.Stop();

            Start();
            Type(E_KEY).ShouldBe("e");
        }

        [Fact]
        public void A_recording_that_ends_keeps_no_memory()
        {
            string changed = KEYMAP.Replace("[ e, E ]", "[ c, C ]", StringComparison.Ordinal);

            NativeHeap.GrowthOver(50, () =>
            {
                _keymap = KEYMAP;
                Start();
                Type(E_KEY).ShouldBe("e");

                _keymap = changed;
                _keys.Click();
                Type(E_KEY).ShouldBe("c");
                _keys.Stop();
            }).ShouldBeLessThan(125_000);
        }

        [Fact]
        public void The_compositors_own_keymap_types_a_space()
        {
            SkipUnlessOnADesktop();
            using KeyTextService keys = new KeyTextService(_active);

            long began = TimeProvider.System.GetTimestamp();
            keys.Start().ShouldBeNull();
            TimeSpan start = TimeProvider.System.GetElapsedTime(began);

            keys.Click();
            began = TimeProvider.System.GetTimestamp();
            keys.Press(SPACE_KEY).ShouldBe(" ");
            TestContext.Current.TestOutputHelper?.WriteLine($"Started in {start.TotalMilliseconds:0.0} ms, read again in {TimeProvider.System.GetElapsedTime(began).TotalMilliseconds:0.0} ms.");
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Start()
        {
            _keys.Start().ShouldBeNull();
        }

        // Each key let go before the next, and what they typed together.
        private string Type(params int[] keys)
        {
            StringBuilder text = new StringBuilder();
            foreach (int key in keys)
            {
                text.Append(_keys.Press(key));
                _keys.Release(key);
            }

            return text.ToString();
        }

        // The desktop lights the key as it goes down.
        private void Lock(int key, string light)
        {
            _keys.Press(key).ShouldBeNull();
            Light(light, isOn: true);
            _keys.Release(key);
        }

        private void Light(string name, bool isOn)
        {
            File.WriteAllText(Path.Combine(_folder, name, "brightness"), isOn ? "1\n" : "0\n");
        }

    }
}
