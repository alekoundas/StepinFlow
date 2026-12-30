using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;
using Platform.Windows.SystemPermission;
using Tests.Shared.Ports;

namespace Platform.Windows.Tests.SystemPermission
{
    /// <summary>Windows grants every program what Linux asks the person for.</summary>
    public sealed class SystemPermissionServiceTests : BaseSystemPermissionServiceTests
    {
        private readonly SystemPermissionService _permissions = new SystemPermissionService();

        protected override Task<ISystemPermissionService> OpenAsync()
        {
            return Task.FromResult<ISystemPermissionService>(_permissions);
        }

        [Fact]
        public void Everything_is_granted_and_nothing_is_asked()
        {
            _permissions.StartAtLaunch();

            SystemPermissionStatusDto status = _permissions.GetStatus();

            status.IsAsked.ShouldBeFalse();
            (status.Desktop.State, status.Input.State).ShouldBe((PermissionStateEnum.GRANTED, PermissionStateEnum.GRANTED));
            (status.Window, status.BrowserTabs).ShouldBe((null, null));
        }

        [Fact]
        public void There_is_nothing_to_request_or_to_stop()
        {
            _permissions.RequestDesktop().ShouldBeFalse();
            _permissions.StopDesktop().ShouldBeFalse();
            _permissions.RequestInput().ShouldBeFalse();
            _permissions.StopInput().ShouldBeFalse();
            _permissions.RequestWindow().ShouldBeFalse();
            _permissions.StopWindow().ShouldBeFalse();
            _permissions.RequestBrowserTabs().ShouldBeFalse();
            _permissions.StopBrowserTabs().ShouldBeFalse();
        }
    }
}
