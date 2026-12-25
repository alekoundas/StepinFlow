using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Whether executions skip a step.</summary>
    public sealed class SetFlowStepDisabledHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_step_is_disabled_and_enabled_again()
        {
            FlowStep wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait" };
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, wait);

            foreach (bool isDisabled in new[] { true, false })
            {
                await _app.DoAsync("FlowStep.setDisabled", new FlowStepDisabledDto { FlowStepId = wait.Id, IsDisabled = isDisabled });

                (await _app.CallAsync<FlowStepDto>("FlowStep.get", wait.Id)).IsDisabled.ShouldBe(isDisabled);
            }
        }

        [Fact]
        public async Task A_branch_and_a_step_that_is_gone_are_refused()
        {
            FlowStep success = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success" };
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, success);

            (await _app.RefusedAsync("FlowStep.setDisabled", new FlowStepDisabledDto { FlowStepId = success.Id, IsDisabled = true })).ShouldBe("\"Success\" executes nothing of its own, so there is nothing to disable.");
            (await _app.RefusedAsync("FlowStep.setDisabled", new FlowStepDisabledDto { FlowStepId = 99, IsDisabled = true })).ShouldBe("Entity doesnt exist in the Database!");
        }
    }
}
