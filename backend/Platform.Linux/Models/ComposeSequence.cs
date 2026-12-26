namespace Platform.Linux.Models
{
    /// <summary>
    /// A rule of the compose table applications type with: keysyms pressed one after another, as a
    /// dead key and a letter, and the text they make.
    /// </summary>
    internal class ComposeSequence
    {
        public List<int> Keysyms { get; set; } = new List<int>();

        public string Text { get; set; } = string.Empty;
    }
}
