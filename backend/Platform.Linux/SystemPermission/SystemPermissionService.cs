using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.SystemPermission.BrowserTab;
using Platform.Linux.SystemPermission.Desktop;
using Platform.Linux.SystemPermission.Input;
using Platform.Linux.SystemPermission.Window;

namespace Platform.Linux.SystemPermission
{
    /// <summary>
    /// The permissions, each asked for its own way: desktop control in the desktop's dialog, input
    /// monitoring with an admin password, on GNOME window control, with an extension, and browser tabs,
    /// the desktop's accessibility, which launch turns on. Says all of them to Home's card and the
    /// banner after every change of one. The hook runs while input monitoring is on.
    /// </summary>
    public sealed class SystemPermissionService : ISystemPermissionService, IDisposable
    {
        private readonly IIpcBroadcastService _broadcast;
        private readonly DesktopPermission _desktop;
        private readonly InputPermission _input;

        // Null on KDE, whose window manager takes a script from any program.
        private readonly WindowPermission? _window;

        private readonly BrowserTabPermission _browserTabs;

        public SystemPermissionService(RemoteDesktopSession session, IIpcBroadcastService broadcast, IInputListenerPlatform inputListenerPlatform, TimeProvider timeProvider)
        {
            _broadcast = broadcast;
            _desktop = new DesktopPermission(session, new PersonPresence(timeProvider), Broadcast);
            _input = new InputPermission(inputListenerPlatform, Broadcast);

            if (DesktopEnvironment.IsGnome())
                _window = new WindowPermission(timeProvider, Broadcast);

            _browserTabs = new BrowserTabPermission(Broadcast);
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
                Input = _input.GetStatus(),
                Window = _window?.GetStatus(),
                BrowserTabs = _browserTabs.GetStatus(),
            };
        }

        public void StartAtLaunch()
        {
            // The desktop answers at once where an earlier launch was granted it, and shows its dialog where not.
            _desktop.Request();
            _input.ListenIfGranted();
            _window?.StartAtLaunch();
            _browserTabs.StartAtLaunch();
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

        public bool RequestWindow()
        {
            return _window != null && _window.Request();
        }

        public bool StopWindow()
        {
            return _window != null && _window.Stop();
        }

        public bool RequestBrowserTabs()
        {
            return _browserTabs.Request();
        }

        public bool StopBrowserTabs()
        {
            return _browserTabs.Stop();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Broadcast()
        {
            _ = _broadcast.SendAsync(BroadcastTypeEnum.SYSTEM_PERMISSION_CHANGED, GetStatus()).AsTask();
        }


        // ================================================================
        // Dispose
        // ================================================================

        public void Dispose()
        {
            _desktop.StopWaitingForReturn();
            _input.StopListening();
            _window?.Dispose();
            _browserTabs.Dispose();
        }
    }
}
