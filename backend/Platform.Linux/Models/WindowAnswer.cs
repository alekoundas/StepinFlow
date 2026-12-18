namespace Platform.Linux.Models
{
    /// <summary>What came of a request to StepinFlow's script in the window manager.</summary>
    public class WindowAnswer
    {
        /// <summary>The windows it was about, as they are after it. Empty when there is no such window.</summary>
        public List<LinuxWindow> Windows { get; set; } = new List<LinuxWindow>();

        /// <summary>Why the script could not do it. Empty when it did.</summary>
        public string Error { get; set; } = string.Empty;
    }
}
