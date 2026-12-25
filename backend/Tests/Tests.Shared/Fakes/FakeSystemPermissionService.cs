using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>The permissions, granted until a test turns one off. Records the stops it is asked for.</summary>
    public sealed class FakeSystemPermissionService : ISystemPermissionService
    {
        public PermissionStateEnum DesktopState { get; set; } = PermissionStateEnum.GRANTED;
        public PermissionStateEnum InputState { get; set; } = PermissionStateEnum.GRANTED;

        /// <summary>Null as on Windows, which has no switch for them.</summary>
        public PermissionStateEnum? BrowserTabsState { get; set; }

        /// <summary>Each request and stop, as "request desktop".</summary>
        public List<string> Calls { get; } = new List<string>();

        /// <summary>True for a permission that is on already, or off, or not there to ask for.</summary>
        public bool Refuses { get; set; }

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

            if (BrowserTabsState != null)
                status.BrowserTabs = new PermissionStatusDto { State = BrowserTabsState.Value };

            return status;
        }

        public void StartAtLaunch()
        {
        }

        public bool RequestDesktop()
        {
            return Answer("request desktop");
        }

        public bool StopDesktop()
        {
            return Answer("stop desktop");
        }

        public bool RequestInput()
        {
            return Answer("request input");
        }

        public bool StopInput()
        {
            return Answer("stop input");
        }

        public bool RequestWindow()
        {
            return Answer("request window");
        }

        public bool StopWindow()
        {
            return Answer("stop window");
        }

        public bool RequestBrowserTabs()
        {
            return Answer("request browser tabs");
        }

        public bool StopBrowserTabs()
        {
            return Answer("stop browser tabs");
        }

        private bool Answer(string call)
        {
            Calls.Add(call);
            OnCall?.Invoke();
            return !Refuses;
        }
    }
}
