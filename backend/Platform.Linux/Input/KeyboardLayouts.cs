using Platform.Linux.Models;
using Platform.Linux.Native;
using System.Text;

namespace Platform.Linux.Input
{
    /// <summary>
    /// Typed text on the desktop's layouts. A keysym GNOME is sent, and a key KDE is sent, type on the
    /// active layout only, so a character the active one lacks is typed on a layout that has it: what
    /// each layout types is read from the desktop's keymap, and the text cut into stretches, one layout each.
    /// </summary>
    public static class KeyboardLayouts
    {
        // dead_grave to dead_longsolidusoverlay: a key that types nothing itself, and changes the next.
        private const int DEAD_KEY_FIRST = 0xfe50;
        private const int DEAD_KEY_LAST = 0xfe93;

        // The keys held down for the second level and the third, by GNOME itself and by StepinFlow on KDE.
        private const int SHIFT_L = 0xffe1;
        private const int ISO_LEVEL3_SHIFT = 0xfe03;

        // The keymap numbers each key 8 above its evdev code.
        private const int EVDEV_OFFSET = 8;

        /// <summary>The desktop's layouts, from the keymap it has now, composed as its applications do. As Read for the rest.</summary>
        public static List<KeyboardLayout> ReadDesktop(bool isGnome)
        {
            string? keymap = NativeScreen.ReadKeymap(out string error);
            if (keymap == null)
                throw new InvalidOperationException(error);

            return Read(keymap, isGnome, ComposeLocale());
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
                throw new InvalidOperationException("libxkbcommon, which reads the keyboard layouts, is not installed.");

            try
            {
                nint keymap = NativeXkb.NewKeymap(context, keymapText);
                if (keymap == 0)
                    throw new InvalidOperationException("the desktop's keymap could not be read.");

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

        /// <summary>The characters of the text no layout types, each once, in the order they come.</summary>
        public static List<string> Untypable(string text, List<KeyboardLayout> layouts)
        {
            List<string> untypable = new List<string>();
            foreach (int character in Characters(text))
            {
                string named = char.ConvertFromUtf32(character);
                if (!layouts.Any(x => x.Presses.ContainsKey(character)) && !untypable.Contains(named))
                    untypable.Add(named);
            }

            return untypable;
        }

        /// <summary>
        /// Whether each layout types each character of the text with the same keysyms, so that for GNOME,
        /// which finds a keysym's key on the active layout, which one is active does not matter.
        /// </summary>
        public static bool IsTypedAlike(string text, List<KeyboardLayout> layouts)
        {
            foreach (int character in Characters(text))
            {
                if (layouts.Any(x => !x.Presses.ContainsKey(character)))
                    return false;

                List<int> first = layouts[0].Presses[character];
                if (layouts.Any(x => !x.Presses[character].SequenceEqual(first)))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// The text in stretches, each on one layout: the active one for as long as it has the characters,
        /// and where it lacks one, the layout that types the most of what follows, the active one first
        /// where two tie. Every character must be on some layout.
        /// </summary>
        public static List<TypedStretch> Stretches(string text, List<KeyboardLayout> layouts, int active)
        {
            List<TypedStretch> stretches = new List<TypedStretch>();
            List<int> characters = Characters(text);
            int current = active;

            for (int i = 0; i < characters.Count; i++)
            {
                if (!Types(layouts, current, characters[i]))
                    current = Longest(layouts, characters, i, active);

                if (stretches.Count == 0 || stretches[^1].Layout != current)
                    stretches.Add(new TypedStretch { Layout = current });

                stretches[^1].Keysyms.AddRange(layouts[current].Presses[characters[i]]);
            }

            return stretches;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The locale applications compose dead keys by: LC_ALL over LC_CTYPE over LANG, as setlocale reads them.
        private static string ComposeLocale()
        {
            foreach (string name in new string[] { "LC_ALL", "LC_CTYPE", "LANG" })
            {
                string? value = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrEmpty(value))
                    return value;
            }

            return "C";
        }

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
                nint state = NativeXkb.NewState(keymap, layout, held);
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

        // A place past the keymap's layouts types nothing.
        private static bool Types(List<KeyboardLayout> layouts, int layout, int character)
        {
            return layout >= 0 && layout < layouts.Count && layouts[layout].Presses.ContainsKey(character);
        }

        private static int Longest(List<KeyboardLayout> layouts, List<int> characters, int start, int active)
        {
            int best = -1;
            int bestLength = 0;

            for (int layout = 0; layout < layouts.Count; layout++)
            {
                int length = 0;
                while (start + length < characters.Count && Types(layouts, layout, characters[start + length]))
                    length++;

                if (length > bestLength || (length == bestLength && length > 0 && layout == active))
                {
                    best = layout;
                    bestLength = length;
                }
            }

            if (best < 0)
                throw new InvalidOperationException($"No layout types {char.ConvertFromUtf32(characters[start])}.");

            return best;
        }
    }
}
