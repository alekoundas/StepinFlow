using Core.Catalogs;
using Core.Enums;

namespace Core.Models.Business
{
    /// <summary>
    /// A recording gesture as its setting binds it: modifiers held, and a mouse button or a key
    /// pressed with them, "VcLeftControl+LEFT_BUTTON" or "VcLeftControl+VcF8", keys in the hook's
    /// names. A modifier is either side of the keyboard, as everywhere a key is named. The hook
    /// matches it to hold the press back from the application, and the recorder to leave its
    /// modifiers out.
    /// </summary>
    public sealed class PressGesture
    {
        private const char SEPARATOR = '+';
        private const string KEY_PREFIX = "Vc";

        // The hook's names for the modifier keys, by the name each is written with.
        private static readonly Dictionary<string, string> ModifiersByKeyName = new Dictionary<string, string>
        {
            ["VcLeftControl"] = KeyCatalog.CTRL,
            ["VcRightControl"] = KeyCatalog.CTRL,
            ["VcLeftAlt"] = KeyCatalog.ALT,
            ["VcRightAlt"] = KeyCatalog.ALT,
            ["VcLeftShift"] = KeyCatalog.SHIFT,
            ["VcRightShift"] = KeyCatalog.SHIFT,
            ["VcLeftMeta"] = KeyCatalog.WIN,
            ["VcRightMeta"] = KeyCatalog.WIN,
        };

        private PressGesture(RecordingGestureEnum gesture, HashSet<string> modifiers, string press)
        {
            Gesture = gesture;
            Modifiers = modifiers;
            Press = press;
        }

        public RecordingGestureEnum Gesture { get; }

        /// <summary>Written as KeyCatalog names them: Ctrl, Alt, Shift, Win.</summary>
        public IReadOnlySet<string> Modifiers { get; }

        /// <summary>The button or the key pressed with them, by the name the setting stores.</summary>
        public string Press { get; }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>
        /// Null for an empty combination, which leaves the gesture unbound, and for one that is not
        /// modifiers and a press: with nothing held, a press is a click or a key typed.
        /// </summary>
        public static PressGesture? Parse(RecordingGestureEnum gesture, string combination)
        {
            string[] parts = combination.Split(SEPARATOR, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length < 2 || !IsPress(parts[^1]))
                return null;

            HashSet<string> modifiers = new HashSet<string>();
            foreach (string keyName in parts[..^1])
            {
                string? modifier = ModifierOf(keyName);
                if (modifier == null)
                    return null;

                modifiers.Add(modifier);
            }

            return new PressGesture(gesture, modifiers, parts[^1]);
        }

        /// <summary>The modifier a key of the hook's is, or null when it is not one.</summary>
        public static string? ModifierOf(string keyName)
        {
            return ModifiersByKeyName.GetValueOrDefault(keyName);
        }

        /// <summary>Exactly these modifiers are held, and this button or key went down.</summary>
        public bool Matches(IReadOnlySet<string> heldModifiers, string press)
        {
            return press == Press && Modifiers.SetEquals(heldModifiers);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // A mouse button, or any key that is not a modifier itself.
        private static bool IsPress(string name)
        {
            if (name.StartsWith(KEY_PREFIX, StringComparison.Ordinal))
                return ModifierOf(name) == null;

            return Enum.TryParse(name, out CursorButtonTypeEnum _);
        }
    }
}
