using Core.Models.Dtos;

namespace Core.Ports
{
    /// <summary>
    /// The permissions StepinFlow needs from the system. Desktop control: seeing the screen and
    /// pressing keys and buttons. Input monitoring: hearing the keyboard and mouse, for the hotkeys,
    /// picking on the screen and recording. Windows grants both to every program. Linux asks the
    /// person for each: desktop control in the desktop's own dialog, input monitoring with an admin
    /// password.
    ///
    /// Window control, finding and changing other programs' windows, is a third on GNOME alone, where
    /// it takes an extension of StepinFlow's own. Only the steps that use a window need it, and a
    /// recording to say what was clicked.
    ///
    /// Browser tabs, the desktop's switch for accessibility on Linux, which a browser's tabs and what
    /// was clicked are read through, is a fourth, needed as the first two are. StepinFlow turns it on
    /// itself as it starts, and the person may turn it off.
    ///
    /// Every change is broadcast as SYSTEM_PERMISSION_CHANGED, with all of them.
    /// </summary>
    public interface ISystemPermissionService
    {
        SystemPermissionStatusDto GetStatus();

        /// <summary>
        /// Once, as the app starts: asks for desktop control, which the desktop answers at once where
        /// it remembers the person allowing it, starts hearing the keyboard and mouse where input
        /// monitoring is on already, and turns browser tabs on where they are off. Window control is
        /// not asked for, only looked at.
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

        /// <summary>
        /// Starts the request and returns: StepinFlow's extension is put in GNOME, which takes a sign-out
        /// the first time. False when it is on, being requested, or not needed or available here.
        /// </summary>
        bool RequestWindow();

        /// <summary>Starts the stop and returns: the extension is removed. False when there is none.</summary>
        bool StopWindow();

        /// <summary>
        /// Starts turning the desktop's accessibility on and returns. A browser looks at it only as it
        /// starts. False when it is on, being turned, or not available here.
        /// </summary>
        bool RequestBrowserTabs();

        /// <summary>Starts turning the desktop's accessibility off, for every program, and returns. False when it is not on.</summary>
        bool StopBrowserTabs();
    }
}
