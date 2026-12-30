using System.Drawing;

namespace Platform.Linux.Tests.Wayland
{
    /// <summary>A monitor of the fake compositor.</summary>
    public sealed class FakeOutput
    {
        public string Name { get; set; } = "DP-1";
        public string Description { get; set; } = "Dell Inc. DELL U2720Q";

        /// <summary>Where it starts in the desktop's space, as every desktop says.</summary>
        public Point Place { get; set; }

        /// <summary>Its place and size there, as only xdg-output says.</summary>
        public Rectangle Logical { get; set; } = new Rectangle(0, 0, 1920, 1080);

        /// <summary>Its pixels, before it is turned.</summary>
        public Size Mode { get; set; } = new Size(1920, 1080);

        public int Scale { get; set; } = 1;

        /// <summary>Odd where it is turned a quarter, and from four on mirrored too.</summary>
        public int Transform { get; set; }
    }
}
