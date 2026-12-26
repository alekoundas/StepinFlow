using Platform.Linux.Models;
using Platform.Linux.Windowing.Models;

namespace Platform.Linux.Windowing
{
    /// <summary>
    /// StepinFlow's own script inside the desktop's window manager: on Wayland only that sees every
    /// program's windows. Each desktop has a script of its own and its own way to reach it, and both
    /// scripts know the same requests.
    /// </summary>
    internal interface IWindowScript
    {
        /// <summary>
        /// Has the script do one thing, and waits for the windows it was about, as they are after it.
        /// Throws when the window manager does not answer.
        /// </summary>
        List<DesktopWindow> Ask(WindowRequest request);
    }
}
