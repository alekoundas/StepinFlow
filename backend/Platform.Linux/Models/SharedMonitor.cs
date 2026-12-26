using System.Drawing;

namespace Platform.Linux.Models
{
    /// <summary>
    /// A monitor the person shared in the desktop's dialog: its stream, and where it is in both coordinate spaces.
    /// </summary>
    internal class SharedMonitor
    {
        /// <summary>The connector, DP-1, as Wayland names it.</summary>
        public string DeviceId { get; set; } = string.Empty;

        public string FriendlyName { get; set; } = string.Empty;

        public bool IsPrimary { get; set; }

        /// <summary>Its stream's PipeWire node, which the pointer's moves name.</summary>
        public uint NodeId { get; set; }

        /// <summary>The stream's index in the C library.</summary>
        public int StreamIndex { get; set; }

        /// <summary>In the compositor's logical space, where KDE moves the pointer.</summary>
        public Rectangle LogicalBounds { get; set; }

        /// <summary>In physical pixels, the space Core keeps: the stream's own image size.</summary>
        public Rectangle Bounds { get; set; }
    }
}
