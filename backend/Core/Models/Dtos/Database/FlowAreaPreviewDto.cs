namespace Core.Models.Dtos
{
    /// <summary>
    /// What an area resolves to on this machine right now, with an optional screenshot of it.
    /// Powers the Preview button and, later, the import binding report.
    /// </summary>
    public class FlowAreaPreviewDto
    {
        public bool IsResolved { get; set; }
        public string? ErrorMessage { get; set; }

        public int LocationX { get; set; }
        public int LocationY { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }

        /// <summary>
        /// The DPI of the monitor holding most of it. What a capture inside it records, so the
        /// pixels can follow the monitor on another screen.
        /// </summary>
        public int Dpi { get; set; }

        /// <summary>
        /// The size its contents are sized by: its game's area when it scales with area, else its own.
        /// What a capture inside it records, so a template can follow the game's size.
        /// </summary>
        public int ScalingAreaWidth { get; set; }
        public int ScalingAreaHeight { get; set; }

        /// <summary>JPEG bytes, arrives in the renderer as base64.</summary>
        public byte[]? Screenshot { get; set; }
    }
}
