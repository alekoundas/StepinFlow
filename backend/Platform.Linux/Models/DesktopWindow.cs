using System.Drawing;

namespace Platform.Linux.Models
{
    /// <summary>A window as the desktop's window manager has it, placed in its logical space.</summary>
    internal class DesktopWindow
    {
        public string Id { get; set; } = string.Empty;
        public int ProcessId { get; set; }
        public string Title { get; set; } = string.Empty;

        /// <summary>What its program calls itself: an X11 window's WM_CLASS, a Wayland one's application id.</summary>
        public string WindowClass { get; set; } = string.Empty;

        /// <summary>With its title bar and borders.</summary>
        public RectangleF Outside { get; set; }

        /// <summary>The same as its outside where the program draws its own title bar.</summary>
        public RectangleF Inside { get; set; }

        /// <summary>All its program paints: with the shadow, where the program draws that too. Empty while GNOME still has an older extension.</summary>
        public RectangleF Surface { get; set; }

        /// <summary>It has the keys, or a dialog of it has.</summary>
        public bool IsInFront { get; set; }

        public bool IsMinimized { get; set; }

        /// <summary>Full screen, maximised or in a tile, so its size is not its own.</summary>
        public bool IsFilling { get; set; }

        public bool IsCloseable { get; set; }
    }
}
