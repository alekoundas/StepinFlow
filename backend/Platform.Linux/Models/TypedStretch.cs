namespace Platform.Linux.Models
{
    /// <summary>A stretch of typed text that one layout types, as the keysyms to press in turn.</summary>
    public class TypedStretch
    {
        /// <summary>Its place in the desktop's keymap.</summary>
        public int Layout { get; set; }

        public List<int> Keysyms { get; set; } = new List<int>();
    }
}
