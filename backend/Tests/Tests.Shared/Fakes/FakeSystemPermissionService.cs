using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>The permissions, granted until a test says otherwise, and what was asked of them.</summary>
    public sealed class FakeSystemPermissionService : ISystemPermissionService
    {
        public PermissionStateEnum DesktopState { get; set; } = PermissionStateEnum.GRANTED;
        public PermissionStateEnum InputState { get; set; } = PermissionStateEnum.GRANTED;

        /// <summary>Null as everywhere but on GNOME, which alone asks for it.</summary>
        public PermissionStateEnum? WindowState { get; set; }

        /// <summary>Null as on Windows, which has no switch for them.</summary>
        public PermissionStateEnum? BrowserTabsState { get; set; }

        /// <summary>Each request and stop, as "request desktop".</summary>
        public List<string> Calls { get; } = new List<string>();

        /// <summary>What else happens as one is requested or stopped.</summary>
        public Action? OnCall { get; set; }

        public SystemPermissionStatusDto GetStatus()
        {
            SystemPermissionStatusDto status = new SystemPermissionStatusDto
            {
                IsAsked = true,
                Desktop = new PermissionStatusDto { State = DesktopState },
                Input = new PermissionStatusDto { State = InputState },
            };

            if (WindowState != null)
                status.Window = new PermissionStatusDto { State = WindowState.Value };
            if (BrowserTabsState != null)
                status.BrowserTabs = new PermissionStatusDto { State = BrowserTabsState.Value };

            return status;
        }

        /// <summary>Every one there is, as GNOME has them.</summary>
        public void SetAll(PermissionStateEnum state)
        {
            DesktopState = state;
            InputState = state;
            WindowState = state;
            BrowserTabsState = state;
        }

        public void StartAtLaunch()
        {
        }

        public bool RequestDesktop()
        {
            return Answer("request desktop", DesktopState == PermissionStateEnum.NOT_GRANTED);
        }

        public bool StopDesktop()
        {
            return Answer("stop desktop", DesktopState == PermissionStateEnum.GRANTED);
        }

        public bool RequestInput()
        {
            return Answer("request input", InputState == PermissionStateEnum.NOT_GRANTED);
        }

        public bool StopInput()
        {
            return Answer("stop input", InputState == PermissionStateEnum.GRANTED);
        }

        public bool RequestWindow()
        {
            return Answer("request window", WindowState == PermissionStateEnum.NOT_GRANTED);
        }

        public bool StopWindow()
        {
            return Answer("stop window", WindowState == PermissionStateEnum.GRANTED);
        }

        public bool RequestBrowserTabs()
        {
            return Answer("request browser tabs", BrowserTabsState == PermissionStateEnum.NOT_GRANTED);
        }

        public bool StopBrowserTabs()
        {
            return Answer("stop browser tabs", BrowserTabsState == PermissionStateEnum.GRANTED);
        }

        private bool Answer(string call, bool isTaken)
        {
            Calls.Add(call);
            OnCall?.Invoke();
            return isTaken;
        }
    }
}
