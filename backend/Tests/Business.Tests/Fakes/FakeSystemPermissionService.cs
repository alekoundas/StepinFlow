using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The permissions, granted until a test turns desktop control off, as Linux has it before the person allows it.</summary>
    public sealed class FakeSystemPermissionService : ISystemPermissionService
    {
        public PermissionStateEnum DesktopState { get; set; } = PermissionStateEnum.GRANTED;

        public SystemPermissionStatusDto GetStatus()
        {
            return new SystemPermissionStatusDto
            {
                IsAsked = true,
                Desktop = new PermissionStatusDto { State = DesktopState },
                Input = new PermissionStatusDto { State = PermissionStateEnum.GRANTED },
            };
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
