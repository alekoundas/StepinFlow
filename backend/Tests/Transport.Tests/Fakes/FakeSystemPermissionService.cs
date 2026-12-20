using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Tests.Fakes
{
    /// <summary>The permissions, granted until a test turns one off. Records the stops it is asked for.</summary>
    public sealed class FakeSystemPermissionService : ISystemPermissionService
    {
        public PermissionStateEnum DesktopState { get; set; } = PermissionStateEnum.GRANTED;
        public PermissionStateEnum InputState { get; set; } = PermissionStateEnum.GRANTED;

        /// <summary>Null as on Windows, which has no switch for them.</summary>
        public PermissionStateEnum? BrowserTabsState { get; set; }

        public bool WasDesktopStopped { get; private set; }
        public bool WasInputStopped { get; private set; }
        public bool WasWindowStopped { get; private set; }
        public bool WasBrowserTabsStopped { get; private set; }

        public SystemPermissionStatusDto GetStatus()
        {
            SystemPermissionStatusDto status = new SystemPermissionStatusDto
            {
                IsAsked = true,
                Desktop = new PermissionStatusDto { State = DesktopState },
                Input = new PermissionStatusDto { State = InputState },
            };

            if (BrowserTabsState != null)
                status.BrowserTabs = new PermissionStatusDto { State = BrowserTabsState.Value };

            return status;
        }

        public void StartAtLaunch()
        {
        }

        public bool RequestDesktop()
        {
            return false;
        }

        public bool StopDesktop()
        {
            WasDesktopStopped = true;
            return true;
        }

        public bool RequestInput()
        {
            return false;
        }

        public bool StopInput()
        {
            WasInputStopped = true;
            return true;
        }

        public bool RequestWindow()
        {
            return false;
        }

        public bool StopWindow()
        {
            WasWindowStopped = true;
            return true;
        }

        public bool RequestBrowserTabs()
        {
            return false;
        }

        public bool StopBrowserTabs()
        {
            WasBrowserTabsStopped = true;
            return true;
        }
    }
}
