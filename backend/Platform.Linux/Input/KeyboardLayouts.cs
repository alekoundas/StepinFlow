using Platform.Linux.Input.Models;
using Platform.Linux.Models;
using Platform.Linux.Native;
using System.Text;

namespace Platform.Linux.Input
{
    /// <summary>
    /// What the desktop's layouts type, read from its keymap. A keysym GNOME is sent, and a key KDE is
    /// sent, type on the active layout only, so a text is typed by what that layout has for each character.
    /// </summary>
    internal static class KeyboardLayouts
    {
        // dead_grave to dead_longsolidusoverlay: a key that types nothing itself, and changes the next.
        private const int DEAD_KEY_FIRST = 0xfe50;
        private const int DEAD_KEY_LAST = 0xfe93;

        // The keys held down for the second level and the third, by GNOME itself and by StepinFlow on KDE.
        private const int SHIFT_L = 0xffe1;
        private const int ISO_LEVEL3_SHIFT = 0xfe03;

        /// <summary>The keymap numbers each key 8 above its evdev code.</summary>
        public const int EVDEV_OFFSET = 8;

        public const string NO_LIBRARY = "libxkbcommon, which reads the keyboard layouts, is not installed.";
        public const string UNREADABLE_KEYMAP = "the desktop's keymap could not be read.";

        /// <summary>The desktop's layouts, from the keymap it has now, composed as its applications do. As Read for the rest.</summary>
        public static List<KeyboardLayout> ReadDesktop(bool isGnome)
        {
            return Read(ReadKeymap(), isGnome, ComposeLocale());
        }

        /// <summary>The desktop's keymap as it is now, as XKB text. Throws why the desktop gives none.</summary>
        public static string ReadKeymap()
        {
            string? keymap = NativeWayland.ReadKeymap(out string error);
            if (keymap == null)
                throw new InvalidOperationException(error);

            return keymap;
        }

        /// <summary>The active one of the keymap's layouts, by its place in it. Throws why the desktop does not say.</summary>
        public static int ActiveOf(int layoutCount, IActiveLayout activeLayout)
        {
            // KWin says it only where there is more than one.
            if (layoutCount == 1)
                return 0;

            int active = activeLayout.Read();
            if (active >= layoutCount)
                throw new InvalidOperationException("the active keyboard layout is not in the desktop's keymap.");

            return active;
        }

        /// <summary>
        /// The active layout. One that lacks some of the text is read again for up to a second once the
        /// presses before it are sent, as a shortcut among them may still be switching it.
        /// </summary>
        public static KeyboardLayout ReadActiveFor(string text, Func<KeyboardLayout> readActive, Action waitForPresses, TimeProvider timeProvider, CancellationToken ct)
        {
            KeyboardLayout layout = readActive();
            if (Untypable(text, layout).Count == 0)
                return layout;

            waitForPresses();

            long began = timeProvider.GetTimestamp();
            while (Untypable(text, layout).Count > 0 && timeProvider.GetElapsedTime(began).TotalSeconds < 1 && !ct.IsCancellationRequested)
            {
                Thread.Sleep(50);
                layout = readActive();
            }

            return layout;
        }

        /// <summary>The locale applications compose dead keys by: LC_ALL over LC_CTYPE over LANG, as setlocale reads them.</summary>
        public static string ComposeLocale()
        {
            foreach (string name in new string[] { "LC_ALL", "LC_CTYPE", "LANG" })
            {
                string? value = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrEmpty(value))
                    return value;
            }

            return "C";
        }

        /// <summary>
        /// What each layout of the desktop's keymap types. GNOME presses a keysym at the first key and
        /// level that have it, and reaches the first three levels only, holding the layout's own Shift or
        /// AltGr. On KDE StepinFlow presses the keys itself, with that Shift, AltGr or both held. A
        /// character no key has comes from the locale's compose table, where dead keys and a key after
        /// them make it. Throws why the keymap cannot be read.
        /// </summary>
        public static List<KeyboardLayout> Read(string keymapText, bool isGnome, string locale)
        {
            nint context = NativeXkb.NewContext();
            if (context == 0)
                throw new InvalidOperationException(NO_LIBRARY);

            try
            {
                nint keymap = NativeXkb.NewKeymap(context, keymapText);
                if (keymap == 0)
                    throw new InvalidOperationException(UNREADABLE_KEYMAP);

                try
                {
                    List<ComposeSequence> sequences = NativeXkb.ComposeSequences(context, locale);
                    List<KeyboardLayout> layouts = new List<KeyboardLayout>();
                    for (int layout = 0; layout < NativeXkb.LayoutCount(keymap); layout++)
                        layouts.Add(ReadLayout(keymap, layout, isGnome, sequences));

                    return layouts;
                }
                finally
                {
                    NativeXkb.FreeKeymap(keymap);
                }
            }
            finally
            {
                NativeXkb.FreeContext(context);
            }
        }

        /// <summary>The characters of the text the layout does not type, each once, in the order they come.</summary>
        public static List<string> Untypable(string text, KeyboardLayout layout)
        {
            List<string> untypable = new List<string>();
            foreach (int character in Characters(text))
            {
                string named = char.ConvertFromUtf32(character);
                if (!layout.Presses.ContainsKey(character) && !untypable.Contains(named))
                    untypable.Add(named);
            }

            return untypable;
        }

        /// <summary>
        /// The keysyms that type each character of the text, in turn: one, or for an accent no key has the
        /// dead key and the letter. The layout must have every character.
        /// </summary>
        public static List<List<int>> Presses(string text, KeyboardLayout layout)
        {
            return Characters(text).Select(x => layout.Presses[x]).ToList();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static KeyboardLayout ReadLayout(nint keymap, int layout, bool isGnome, List<ComposeSequence> sequences)
        {
            // Each keysym at the first level that has it, keys in order, as the desktop looks it up.
            List<int> keysyms = new List<int>();
            Dictionary<int, int> levels = new Dictionary<int, int>();

            int max = NativeXkb.MaxKeycode(keymap);
            for (int keycode = NativeXkb.MinKeycode(keymap); keycode < max; keycode++)
            {
                int levelCount = NativeXkb.LevelCount(keymap, keycode, layout);
                for (int level = 0; level < levelCount; level++)
                {
                    foreach (int keysym in NativeXkb.Keysyms(keymap, keycode, layout, level))
                    {
                        if (levels.TryAdd(keysym, level))
                            keysyms.Add(keysym);
                    }
                }
            }

            Dictionary<int, KeyStroke> strokes = new Dictionary<int, KeyStroke>();
            if (!isGnome)
                strokes = Strokes(keymap, layout);

            HashSet<int> typed = new HashSet<int>();
            Dictionary<int, List<int>> presses = new Dictionary<int, List<int>>();
            foreach (int keysym in keysyms)
            {
                if (!IsReached(keysym, levels, strokes, isGnome))
                    continue;

                typed.Add(keysym);
                int character = NativeXkb.Character(keysym);
                if (character != 0 && !IsDeadKey(keysym))
                    presses.TryAdd(character, new List<int> { keysym });
            }

            // Then what no key has: the shortest sequence of the compose table that makes it.
            foreach (ComposeSequence sequence in sequences)
            {
                if (!IsDeadKeyFirst(sequence.Keysyms) || !sequence.Keysyms.All(typed.Contains) || sequence.Text.Length == 0)
                    continue;

                if (!Rune.TryGetRuneAt(sequence.Text, 0, out Rune made) || made.Utf16SequenceLength != sequence.Text.Length)
                    continue;

                if (!presses.TryGetValue(made.Value, out List<int>? before) || sequence.Keysyms.Count < before.Count)
                    presses[made.Value] = sequence.Keysyms.ToList();
            }

            return new KeyboardLayout { Name = NativeXkb.LayoutName(keymap, layout), Presses = presses, Strokes = strokes };
        }

        // GNOME holds Shift for the second level and AltGr for the third, where the layout has them
        // unshifted, and presses a key of any other level as it is, which types its first.
        private static bool IsReached(int keysym, Dictionary<int, int> levels, Dictionary<int, KeyStroke> strokes, bool isGnome)
        {
            if (!isGnome)
                return strokes.ContainsKey(keysym);

            int level = levels[keysym];
            if (level == 0)
                return true;

            if (level == 1)
                return levels.TryGetValue(SHIFT_L, out int shift) && shift == 0;

            if (level == 2)
                return levels.TryGetValue(ISO_LEVEL3_SHIFT, out int levelThree) && levelThree == 0;

            return false;
        }

        // Each keysym by the key that types it with the fewest keys held, then the first key: none, the
        // layout's Shift, its AltGr, then both, each the first key whose first level types it.
        private static Dictionary<int, KeyStroke> Strokes(nint keymap, int layout)
        {
            int min = NativeXkb.MinKeycode(keymap);
            int max = NativeXkb.MaxKeycode(keymap);
            int shift = UnshiftedKey(keymap, layout, SHIFT_L);
            int altGr = UnshiftedKey(keymap, layout, ISO_LEVEL3_SHIFT);

            List<List<int>> holds = new List<List<int>> { new List<int>() };
            if (shift != 0)
                holds.Add(new List<int> { shift });
            if (altGr != 0)
                holds.Add(new List<int> { altGr });
            if (shift != 0 && altGr != 0)
                holds.Add(new List<int> { shift, altGr });

            Dictionary<int, KeyStroke> strokes = new Dictionary<int, KeyStroke>();
            foreach (List<int> held in holds)
            {
                nint state = NativeXkb.NewState(keymap, layout, held, isCapsLockOn: false, isNumLockOn: false);
                if (state == 0)
                    continue;

                try
                {
                    for (int keycode = min; keycode < max; keycode++)
                    {
                        if (held.Contains(keycode))
                            continue;

                        foreach (int keysym in NativeXkb.StateKeysyms(state, keycode))
                            strokes.TryAdd(keysym, new KeyStroke { Key = keycode - EVDEV_OFFSET, Held = held.Select(x => x - EVDEV_OFFSET).ToList() });
                    }
                }
                finally
                {
                    NativeXkb.FreeState(state);
                }
            }

            return strokes;
        }

        // The first key whose first level types the keysym; 0 for none.
        private static int UnshiftedKey(nint keymap, int layout, int keysym)
        {
            int max = NativeXkb.MaxKeycode(keymap);
            for (int keycode = NativeXkb.MinKeycode(keymap); keycode < max; keycode++)
            {
                if (NativeXkb.Keysyms(keymap, keycode, layout, 0).Contains(keysym))
                    return keycode;
            }

            return 0;
        }

        // Dead keys, then one key: a Compose key the layouts have none of, and none started by one.
        private static bool IsDeadKeyFirst(List<int> keysyms)
        {
            if (keysyms.Count < 2)
                return false;

            for (int i = 0; i < keysyms.Count - 1; i++)
            {
                if (!IsDeadKey(keysyms[i]))
                    return false;
            }

            return true;
        }

        private static bool IsDeadKey(int keysym)
        {
            return keysym >= DEAD_KEY_FIRST && keysym <= DEAD_KEY_LAST;
        }

        // What the layouts look the text up by: a line break is Return, and a control character other
        // than a tab or a backspace types nothing, as on a keyboard.
        private static List<int> Characters(string text)
        {
            List<int> characters = new List<int>();
            foreach (Rune rune in text.EnumerateRunes())
            {
                int character = rune.Value;
                if (character == '\n')
                    character = '\r';

                if (Rune.IsControl(rune) && character != '\r' && character != '\t' && character != '\b')
                    continue;

                characters.Add(character);
            }

            return characters;
        }
    }
}
