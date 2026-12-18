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

        public bool WasDesktopStopped { get; private set; }
        public bool WasInputStopped { get; private set; }
        public bool WasWindowStopped { get; private set; }

        public SystemPermissionStatusDto GetStatus()
        {
            return new SystemPermissionStatusDto
            {
                IsAsked = true,
                Desktop = new PermissionStatusDto { State = DesktopState },
                Input = new PermissionStatusDto { State = InputState },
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
    }
}
