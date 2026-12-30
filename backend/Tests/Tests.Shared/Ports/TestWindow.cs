using System.Drawing;

namespace Tests.Shared.Ports
{
    /// <summary>A window for <see cref="BaseWindowServiceTests"/>: an ordinary one, but for what a test sets.</summary>
    public sealed class TestWindow
    {
        public string Title { get; set; } = "Notes";

        /// <summary>The whole of it, title bar and borders included, in physical pixels.</summary>
        public Rectangle Place { get; set; } = new Rectangle(100, 80, 700, 500);

        public bool IsMinimised { get; set; }
        public bool IsFixedSize { get; set; }
        public bool AsksBeforeClosing { get; set; }
    }
}
