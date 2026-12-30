using Business.Engine;
using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Stop button of each permission: StopDesktop, StopInput, StopWindow and StopBrowserTabs.</summary>
    public sealed class StopPermissionHandlersTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Theory]
        [InlineData("stopDesktop", "stop desktop", "Desktop control is not on, or cannot be stopped on this desktop.")]
        [InlineData("stopInput", "stop input", "Input monitoring is not on, or cannot be stopped on this desktop.")]
        [InlineData("stopWindow", "stop window", "Window control is not on, or not asked for on this desktop.")]
        [InlineData("stopBrowserTabs", "stop browser tabs", "Browser tabs are not on, or not available on this desktop.")]
        public async Task Its_own_permission_is_stopped_and_a_refusal_says_why(string action, string stopped, string refusal)
        {
            _app.Permissions.SetAll(PermissionStateEnum.GRANTED);
            await _app.DoAsync($"SystemPermission.{action}");
            _app.Permissions.Calls.ShouldBe([stopped]);

            _app.Permissions.SetAll(PermissionStateEnum.NOT_GRANTED);
            (await _app.RefusedAsync($"SystemPermission.{action}")).ShouldBe(refusal);
        }

        // First the flow, so it ends as stopped rather than failing at its next step.
        [Theory]
        [InlineData("stopDesktop")]
        [InlineData("stopInput")]
        [InlineData("stopWindow")]
        [InlineData("stopBrowserTabs")]
        public async Task The_flow_executing_is_stopped_before_the_permission_ends(string action)
        {
            IExecutionEngine engine = _app.Service<IExecutionEngine>();
            EngineStateEnum? asItEnded = null;
            _app.Permissions.SetAll(PermissionStateEnum.GRANTED);
            _app.Permissions.OnCall = () => asItEnded = engine.GetState().State;
            int executionId = await _app.StartWaitingAsync();

            await _app.DoAsync($"SystemPermission.{action}");
            await engine.Completion;

            asItEnded.ShouldNotBeNull().ShouldBeOneOf(EngineStateEnum.STOPPING, EngineStateEnum.FINISHED);
            (await _app.CallAsync<ExecutionDto>("Execution.get", executionId)).Status.ShouldBe(ExecutionStatusEnum.STOPPED);
        }
    }
}
