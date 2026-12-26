using System.Drawing;

namespace Platform.Linux.Models
{
    /// <summary>
    /// A monitor as the compositor describes it over Wayland: wl_output, with xdg-output's place in
    /// the logical space.
    /// </summary>
    internal class WaylandOutput
    {
        /// <summary>The connector, DP-1 or HDMI-A-1.</summary>
        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        /// <summary>Where it is in the compositor's logical space, the one windows and the pointer use.</summary>
        public Rectangle LogicalBounds { get; set; }

        /// <summary>Its current mode, in pixels, before any rotation.</summary>
        public Size ModeSize { get; set; }

        /// <summary>wl_output's whole-number scale, which rounds a fractional one up.</summary>
        public int Scale { get; set; } = 1;

        /// <summary>wl_output's transform: odd values are turned a quarter.</summary>
        public int Transform { get; set; }
    }
}
