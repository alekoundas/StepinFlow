using Platform.Linux.Enums;

namespace Platform.Linux.Models
{
    /// <summary>What StepinFlow asks its script in KWin.</summary>
    public class KWinRequest
    {
        public KWinRequestTypeEnum Type { get; set; }

        /// <summary>KWin's id of the window, for a request about one.</summary>
        public string WindowId { get; set; } = string.Empty;

        /// <summary>The point AT looks at, or the corner PLACE gives the window, in KWin's logical space.</summary>
        public double X { get; set; }
        public double Y { get; set; }

        /// <summary>The size PLACE gives the window, its title bar and borders included.</summary>
        public double Width { get; set; }
        public double Height { get; set; }
    }
}
