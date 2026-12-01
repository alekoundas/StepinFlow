namespace Business.FlowScript.Models
{
    /// <summary>
    /// A .sflw file as it was read: its text, and the template images in the folder named after it.
    /// </summary>
    internal sealed class FlowScriptFile
    {
        public string Script { get; set; } = string.Empty;

        public string TemplateFolderPath { get; set; } = string.Empty;

        /// <summary>By file name, ignoring case, as Windows and macOS find a file.</summary>
        public Dictionary<string, byte[]> Templates { get; set; } = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
    }
}
