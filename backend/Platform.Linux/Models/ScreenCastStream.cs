using System.Drawing;

namespace Platform.Linux.Models
{
    /// <summary>
    /// One of the streams a ScreenCast start hands over, one per shared monitor, as its answer described it.
    /// </summary>
    internal class ScreenCastStream
    {
        /// <summary>The PipeWire node to receive it from.</summary>
        public uint NodeId { get; set; }

        /// <summary>Where the monitor is in the compositor's logical space; null when the desktop did not say.</summary>
        public Point? Position { get; set; }

        /// <summary>Its size in the compositor's logical space; null when the desktop did not say.</summary>
        public Size? Size { get; set; }
    }
}
