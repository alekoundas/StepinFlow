using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.SystemPermission.Desktop;
using Platform.Linux.SystemPermission.Input;

namespace Platform.Linux.SystemPermission
{
    /// <summary>
    /// Both permissions, each asked for its own way: desktop control in the desktop's dialog, input
    /// monitoring with an admin password. Says both to Home's card and the banner after every change
    /// of either.
    /// </summary>
    public sealed class SystemPermissionService : ISystemPermissionService
    {
        private readonly IIpcBroadcastService _broadcast;
        private readonly DesktopPermission _desktop;
        private readonly InputPermission _input;

        public SystemPermissionService(RemoteDesktopSession session, IIpcBroadcastService broadcast)
        {
            _broadcast = broadcast;
            _desktop = new DesktopPermission(session, Broadcast);
            _input = new InputPermission(Broadcast);
        }


        // ================================================================
        // Public methods
        // ================================================================

        public SystemPermissionStatusDto GetStatus()
        {
            return new SystemPermissionStatusDto
            {
                IsAsked = true,
                Desktop = _desktop.GetStatus(),
                Input = _input.GetStatus()
            };
        }

        public bool RequestDesktop()
        {
            return _desktop.Request();
        }

        public bool StopDesktop()
        {
            return _desktop.Stop();
        }

        public bool RequestInput()
        {
            return _input.Request();
        }

        public bool StopInput()
        {
            return _input.Stop();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Broadcast()
        {
            _ = _broadcast.SendAsync(BroadcastTypeEnum.SYSTEM_PERMISSION_CHANGED, GetStatus()).AsTask();
        }
    }
}
