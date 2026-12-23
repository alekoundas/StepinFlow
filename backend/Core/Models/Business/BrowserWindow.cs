using System.Drawing;

namespace Core.Models.Business
{
    /// <summary>What a browser window shows, as one read found it.</summary>
    public sealed class BrowserWindow
    {
        /// <summary>What its address bar says: its front tab's address. Null when there is none to read.</summary>
        public string? Address { get; init; }

        /// <summary>Its front tab's page, in physical pixels. Empty when there is none to read.</summary>
        public Rectangle Page { get; init; }

        /// <summary>Zero when its tab strip cannot be read.</summary>
        public int TabCount { get; init; }

        /// <summary>Where in the strip its front tab is, from zero. -1 when that cannot be read.</summary>
        public int FrontTab { get; init; } = -1;
    }
}
