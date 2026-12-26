using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Platform.Windows.SystemPermission
{
    /// <summary>
    /// Windows lets every program see the screen, press keys, hear the keyboard and mouse through its
    /// hooks, change other programs' windows and read a browser's tabs, so there is nothing to ask for.
    /// </summary>
    internal sealed class SystemPermissionService : ISystemPermissionService
    {
        public SystemPermissionStatusDto GetStatus()
        {
            return new SystemPermissionStatusDto
            {
                IsAsked = false,
                Desktop = new PermissionStatusDto { State = PermissionStateEnum.GRANTED },
                Input = new PermissionStatusDto { State = PermissionStateEnum.GRANTED },
            };
        }

        // The hook starts with the app, HostedSharpHookService's.
        public void StartAtLaunch()
        {
        }

        public bool RequestDesktop()
        {
            return false;
        }

        public bool StopDesktop()
        {
            return false;
        }

        public bool RequestInput()
        {
            return false;
        }

        public bool StopInput()
        {
            return false;
        }

        public bool RequestWindow()
        {
            return false;
        }

        public bool StopWindow()
        {
            return false;
        }

        public bool RequestBrowserTabs()
        {
            return false;
        }

        public bool StopBrowserTabs()
        {
            return false;
        }
    }
}
