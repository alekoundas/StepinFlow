using Platform.Linux.Models;

namespace Platform.Linux.Windowing.Models
{
    /// <summary>What came of a request to StepinFlow's script in the window manager.</summary>
    internal class WindowAnswer
    {
        /// <summary>The windows it was about, as they are after it. Empty when there is no such window.</summary>
        public List<DesktopWindow> Windows { get; set; } = new List<DesktopWindow>();

        /// <summary>Why the script could not do it. Empty when it did.</summary>
        public string Error { get; set; } = string.Empty;
    }
}
