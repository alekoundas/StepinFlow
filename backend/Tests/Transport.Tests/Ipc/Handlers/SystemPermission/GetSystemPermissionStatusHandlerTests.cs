using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Home's card and the banner.</summary>
    public sealed class GetSystemPermissionStatusHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Each_permission_says_how_it_stands()
        {
            _app.Permissions.DesktopState = PermissionStateEnum.WAITING;
            _app.Permissions.InputState = PermissionStateEnum.NOT_GRANTED;
            _app.Permissions.BrowserTabsState = PermissionStateEnum.GRANTED;

            SystemPermissionStatusDto status = await _app.CallAsync<SystemPermissionStatusDto>("SystemPermission.getStatus");

            (status.Desktop.State, status.Input.State, status.BrowserTabs?.State).ShouldBe((PermissionStateEnum.WAITING, PermissionStateEnum.NOT_GRANTED, PermissionStateEnum.GRANTED));
            status.Window.ShouldBeNull("only GNOME has it");
        }
    }
}
