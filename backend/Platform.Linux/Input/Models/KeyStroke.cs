namespace Platform.Linux.Input.Models
{
    /// <summary>A key as a hand types it on one layout: the key, with the layout's own Shift, AltGr or both held around it.</summary>
    internal class KeyStroke
    {
        /// <summary>Its evdev code, the key's place whatever the layout.</summary>
        public int Key { get; set; }

        /// <summary>The evdev codes of the keys held down around it, in the order they go down; empty for none.</summary>
        public List<int> Held { get; set; } = new List<int>();
    }
}
