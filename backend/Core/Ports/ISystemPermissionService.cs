using Core.Models.Dtos;

namespace Core.Ports
{
    /// <summary>
    /// The two permissions StepinFlow needs from the system. Desktop control: seeing the screen and
    /// pressing keys and buttons. Input monitoring: hearing the keyboard and mouse, for the hotkeys,
    /// picking on the screen and recording. Windows grants both to every program. Linux asks the
    /// person for each: desktop control in the desktop's own dialog, input monitoring with an admin
    /// password. Every change is broadcast as SYSTEM_PERMISSION_CHANGED, with both.
    /// </summary>
    public interface ISystemPermissionService
    {
        SystemPermissionStatusDto GetStatus();

        /// <summary>
        /// Once, as the app starts: asks for desktop control, which the desktop answers at once where
        /// it remembers the person allowing it, and starts hearing the keyboard and mouse where input
        /// monitoring is on already.
        /// </summary>
        void StartAtLaunch();

        /// <summary>
        /// Starts the request and returns: the desktop's dialog shows, unless the desktop remembers the
        /// person allowing it. False when it is on, being requested, or not available here.
        /// </summary>
        bool RequestDesktop();

        /// <summary>
        /// Ends it, and forgets the desktop's answer so the next request shows its dialog again.
        /// False when it is not on.
        /// </summary>
        bool StopDesktop();

        /// <summary>
        /// Starts the request and returns: the desktop asks for an admin password. False when it is
        /// on, being requested, or not available here.
        /// </summary>
        bool RequestInput();

        /// <summary>Starts the stop and returns: the desktop asks for the password again. False when it is not on.</summary>
        bool StopInput();
    }
}
