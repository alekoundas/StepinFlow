using Platform.Linux.Models;
using System.Runtime.InteropServices;

namespace Platform.Linux.Native
{
    /// <summary>
    /// libxkbcommon, which GNOME and KDE describe the keyboard with: the layouts of a keymap, what each
    /// key types on them, and the compose rules applications follow after a dead key.
    /// </summary>
    internal static partial class NativeXkb
    {
        private const string LIBRARY = "libxkbcommon.so.0";

        // A keymap the desktop gave is complete: nothing of the system's files or the environment goes in.
        private const int CONTEXT_NO_DEFAULT_INCLUDES = 1;
        private const int CONTEXT_NO_ENVIRONMENT_NAMES = 2;
        private const int KEYMAP_FORMAT_TEXT_V1 = 1;
        private const int KEY_DOWN = 1;

        [LibraryImport(LIBRARY, EntryPoint = "xkb_context_new")]
        private static partial nint xkb_context_new(int flags);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_context_unref")]
        private static partial void xkb_context_unref(nint context);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_keymap_new_from_string", StringMarshalling = StringMarshalling.Utf8)]
        private static partial nint xkb_keymap_new_from_string(nint context, string text, int format, int flags);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_keymap_unref")]
        private static partial void xkb_keymap_unref(nint keymap);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_keymap_num_layouts")]
        private static partial uint xkb_keymap_num_layouts(nint keymap);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_keymap_layout_get_name")]
        private static partial nint xkb_keymap_layout_get_name(nint keymap, uint layout);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_keymap_min_keycode")]
        private static partial uint xkb_keymap_min_keycode(nint keymap);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_keymap_max_keycode")]
        private static partial uint xkb_keymap_max_keycode(nint keymap);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_keymap_num_levels_for_key")]
        private static partial uint xkb_keymap_num_levels_for_key(nint keymap, uint keycode, uint layout);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_keymap_key_get_syms_by_level")]
        private static partial int xkb_keymap_key_get_syms_by_level(nint keymap, uint keycode, uint layout, uint level, out nint keysyms);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_keysym_to_utf32")]
        private static partial uint xkb_keysym_to_utf32(uint keysym);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_state_new")]
        private static partial nint xkb_state_new(nint keymap);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_state_unref")]
        private static partial void xkb_state_unref(nint state);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_state_update_mask")]
        private static partial int xkb_state_update_mask(nint state, uint depressedMods, uint latchedMods, uint lockedMods, uint depressedLayout, uint latchedLayout, uint lockedLayout);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_state_update_key")]
        private static partial int xkb_state_update_key(nint state, uint keycode, int direction);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_state_key_get_syms")]
        private static partial int xkb_state_key_get_syms(nint state, uint keycode, out nint keysyms);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_compose_table_new_from_locale", StringMarshalling = StringMarshalling.Utf8)]
        private static partial nint xkb_compose_table_new_from_locale(nint context, string locale, int flags);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_compose_table_unref")]
        private static partial void xkb_compose_table_unref(nint table);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_compose_table_iterator_new")]
        private static partial nint xkb_compose_table_iterator_new(nint table);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_compose_table_iterator_next")]
        private static partial nint xkb_compose_table_iterator_next(nint iterator);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_compose_table_iterator_free")]
        private static partial void xkb_compose_table_iterator_free(nint iterator);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_compose_table_entry_sequence")]
        private static partial nint xkb_compose_table_entry_sequence(nint entry, out nuint length);

        [LibraryImport(LIBRARY, EntryPoint = "xkb_compose_table_entry_utf8")]
        private static partial nint xkb_compose_table_entry_utf8(nint entry);


        //==================================================
        // Public methods
        //==================================================

        /// <summary>What the other calls work in; 0 where libxkbcommon is not installed.</summary>
        public static nint NewContext()
        {
            try
            {
                return xkb_context_new(CONTEXT_NO_DEFAULT_INCLUDES | CONTEXT_NO_ENVIRONMENT_NAMES);
            }
            catch (DllNotFoundException)
            {
                return 0;
            }
        }

        public static void FreeContext(nint context)
        {
            xkb_context_unref(context);
        }

        /// <summary>The keymap that XKB text describes; 0 for text that describes none.</summary>
        public static nint NewKeymap(nint context, string text)
        {
            return xkb_keymap_new_from_string(context, text, KEYMAP_FORMAT_TEXT_V1, 0);
        }

        public static void FreeKeymap(nint keymap)
        {
            xkb_keymap_unref(keymap);
        }

        public static int LayoutCount(nint keymap)
        {
            return (int)xkb_keymap_num_layouts(keymap);
        }

        public static string LayoutName(nint keymap, int layout)
        {
            return Marshal.PtrToStringUTF8(xkb_keymap_layout_get_name(keymap, (uint)layout)) ?? string.Empty;
        }

        public static int MinKeycode(nint keymap)
        {
            return (int)xkb_keymap_min_keycode(keymap);
        }

        public static int MaxKeycode(nint keymap)
        {
            return (int)xkb_keymap_max_keycode(keymap);
        }

        /// <summary>A key with fewer layouts than the keymap, as Return, has its first one on the rest.</summary>
        public static int LevelCount(nint keymap, int keycode, int layout)
        {
            return (int)xkb_keymap_num_levels_for_key(keymap, (uint)keycode, (uint)layout);
        }

        /// <summary>The keysyms a key types at a level of a layout, usually one.</summary>
        public static int[] Keysyms(nint keymap, int keycode, int layout, int level)
        {
            int count = xkb_keymap_key_get_syms_by_level(keymap, (uint)keycode, (uint)layout, (uint)level, out nint keysyms);
            int[] result = new int[Math.Max(count, 0)];
            if (count > 0)
                Marshal.Copy(keysyms, result, 0, count);

            return result;
        }

        /// <summary>The code point a keysym types, 0 for one that types none, as Shift.</summary>
        public static int Character(int keysym)
        {
            return (int)xkb_keysym_to_utf32((uint)keysym);
        }

        /// <summary>
        /// The keyboard on a layout with these keys held down, as the desktop works out what a key types
        /// then: their Shift or AltGr in effect, and no lock on. 0 where libxkbcommon has no memory for it.
        /// </summary>
        public static nint NewState(nint keymap, int layout, List<int> heldKeycodes)
        {
            nint state = xkb_state_new(keymap);
            if (state == 0)
                return 0;

            // Both answer which parts of the state changed.
            _ = xkb_state_update_mask(state, 0, 0, 0, 0, 0, (uint)layout);
            foreach (int keycode in heldKeycodes)
                _ = xkb_state_update_key(state, (uint)keycode, KEY_DOWN);

            return state;
        }

        public static void FreeState(nint state)
        {
            xkb_state_unref(state);
        }

        /// <summary>The keysyms a key types in the state, usually one.</summary>
        public static int[] StateKeysyms(nint state, int keycode)
        {
            int count = xkb_state_key_get_syms(state, (uint)keycode, out nint keysyms);
            int[] result = new int[Math.Max(count, 0)];
            if (count > 0)
                Marshal.Copy(keysyms, result, 0, count);

            return result;
        }

        /// <summary>
        /// Every rule of the locale's compose table, the person's own ~/.XCompose in its place where they
        /// have one. Empty where libxkbcommon is older than 1.6, which cannot list them, or the locale has none.
        /// </summary>
        public static List<ComposeSequence> ComposeSequences(nint context, string locale)
        {
            List<ComposeSequence> sequences = new List<ComposeSequence>();
            nint table = xkb_compose_table_new_from_locale(context, locale, 0);
            if (table == 0)
                return sequences;

            try
            {
                nint iterator = xkb_compose_table_iterator_new(table);
                if (iterator == 0)
                    return sequences;

                try
                {
                    for (nint entry = xkb_compose_table_iterator_next(iterator); entry != 0; entry = xkb_compose_table_iterator_next(iterator))
                    {
                        nint keysyms = xkb_compose_table_entry_sequence(entry, out nuint length);
                        int[] sequence = new int[(int)length];
                        if (length > 0)
                            Marshal.Copy(keysyms, sequence, 0, (int)length);

                        sequences.Add(new ComposeSequence
                        {
                            Keysyms = sequence.ToList(),
                            Text = Marshal.PtrToStringUTF8(xkb_compose_table_entry_utf8(entry)) ?? string.Empty,
                        });
                    }
                }
                finally
                {
                    xkb_compose_table_iterator_free(iterator);
                }
            }
            catch (EntryPointNotFoundException)
            {
                return new List<ComposeSequence>();
            }
            finally
            {
                xkb_compose_table_unref(table);
            }

            return sequences;
        }
    }
}
