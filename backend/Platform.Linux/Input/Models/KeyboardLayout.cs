namespace Platform.Linux.Input.Models
{
    /// <summary>
    /// One of the layouts in the desktop's keymap, as text is typed on it: on GNOME by keysym, at the
    /// first key and a level GNOME reaches, and on KDE by the keys StepinFlow presses itself.
    /// </summary>
    internal class KeyboardLayout
    {
        /// <summary>As the keymap names it: English (US), Greek.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// The keysyms that type each character, by its code point: one where a key has it, a dead key
        /// and what follows it for an accent no key has, as έ on the Greek layout.
        /// </summary>
        public Dictionary<int, List<int>> Presses { get; set; } = new Dictionary<int, List<int>>();

        /// <summary>On KDE, the key that types each keysym, by the keysym. Empty on GNOME, which finds a keysym's key itself.</summary>
        public Dictionary<int, KeyStroke> Strokes { get; set; } = new Dictionary<int, KeyStroke>();
    }
}
