using Platform.Linux.Enums;
using System.Drawing;

namespace Platform.Linux.Models
{
    /// <summary>A window as its program has it on the accessibility bus.</summary>
    internal sealed class AccessibleWindow
    {
        public AccessibleNode Node { get; set; } = new AccessibleNode();

        public ToolkitEnum Toolkit { get; set; }

        /// <summary>Where it is, as its program counts: from a corner and in pixels of its own.</summary>
        public Rectangle Bounds { get; set; } = Rectangle.Empty;

        /// <summary>Where the window's inside starts, counted the same. Null when its size is not the desktop's, so nothing in it can be placed.</summary>
        public PointF? Corner { get; set; }
    }
}
