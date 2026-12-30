using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;
using Shouldly;
using Xunit;

namespace Tests.Shared.Ports
{
    /// <summary>
    /// What the calls of Home's card count on from the permissions of any system. Each system's service
    /// passes these, and so does the fake that stands in for it.
    /// </summary>
    public abstract class BaseSystemPermissionServiceTests
    {
        /// <summary>The service, with all that this system turns on without asking a person turned on.</summary>
        protected abstract Task<ISystemPermissionService> OpenAsync();

        [Fact]
        public async Task What_is_on_is_not_requested_again_and_what_is_off_is_not_stopped()
        {
            ISystemPermissionService permissions = await OpenAsync();

            SystemPermissionStatusDto status = permissions.GetStatus();

            ShouldRefuse(status.Desktop, permissions.RequestDesktop, permissions.StopDesktop);
            ShouldRefuse(status.Input, permissions.RequestInput, permissions.StopInput);
            ShouldRefuse(status.Window, permissions.RequestWindow, permissions.StopWindow);
            ShouldRefuse(status.BrowserTabs, permissions.RequestBrowserTabs, permissions.StopBrowserTabs);
        }

        // One this system does not have is neither.
        private static void ShouldRefuse(PermissionStatusDto? permission, Func<bool> request, Func<bool> stop)
        {
            if (permission == null || permission.State == PermissionStateEnum.GRANTED)
                request().ShouldBeFalse();

            if (permission == null || permission.State == PermissionStateEnum.NOT_GRANTED)
                stop().ShouldBeFalse();
        }
    }
}
