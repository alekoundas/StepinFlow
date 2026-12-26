using Platform.Linux.Windowing.Enums;

namespace Platform.Linux.Windowing.Models
{
    /// <summary>What StepinFlow asks its script in the window manager.</summary>
    internal class WindowRequest
    {
        public WindowRequestTypeEnum Type { get; set; }

        /// <summary>The window manager's id of the window, for a request about one.</summary>
        public string WindowId { get; set; } = string.Empty;

        /// <summary>The point AT looks at, or the corner PLACE gives the window, in the logical space.</summary>
        public double X { get; set; }
        public double Y { get; set; }

        /// <summary>The size PLACE gives the window, its title bar and borders included.</summary>
        public double Width { get; set; }
        public double Height { get; set; }
    }
}
