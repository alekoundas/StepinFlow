using Core.Enums;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Request button of each permission: RequestDesktop, RequestInput, RequestWindow and RequestBrowserTabs.</summary>
    public sealed class RequestPermissionHandlersTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Theory]
        [InlineData("requestDesktop", "request desktop", "Desktop control is on, being requested, or not available on this desktop.")]
        [InlineData("requestInput", "request input", "Input monitoring is on, being requested, or not available on this desktop.")]
        [InlineData("requestWindow", "request window", "Window control is on, being requested, or not asked for on this desktop.")]
        [InlineData("requestBrowserTabs", "request browser tabs", "Browser tabs are on, being turned, or not available on this desktop.")]
        public async Task Its_own_permission_is_requested_and_a_refusal_says_why(string action, string requested, string refusal)
        {
            _app.Permissions.SetAll(PermissionStateEnum.NOT_GRANTED);
            await _app.DoAsync($"SystemPermission.{action}");
            _app.Permissions.Calls.ShouldBe([requested]);

            _app.Permissions.SetAll(PermissionStateEnum.GRANTED);
            (await _app.RefusedAsync($"SystemPermission.{action}")).ShouldBe(refusal);
        }
    }
}
