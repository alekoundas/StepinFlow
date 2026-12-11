using Core.Models.Dtos;

namespace Core.Ports
{
    /// <summary>
    /// Whether StepinFlow may see the screen and press keys.
    /// Windows lets every program.
    /// A Wayland desktop on Linux grants it only after the person allows it in the desktop's own dialog.
    /// </summary>
    public interface IDesktopAccessService
    {
        /// <summary>Granted or not, and why not, for the card on Home.</summary>
        DesktopAccessStatusDto GetStatus();

        /// <summary>
        /// Requests access and returns: the desktop asks the person unless it remembers them allowing it.
        /// Broadcast of DESKTOP_ACCESS_STATUS_CHANGE says how it went.
        /// False when it is granted or requested already, or cannot be on this desktop.
        /// </summary>
        bool Request();
    }
}
