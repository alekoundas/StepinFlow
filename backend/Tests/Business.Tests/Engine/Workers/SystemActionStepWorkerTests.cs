using Business.Engine.Workers;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Database;
using static Business.Tests.TestToken;

namespace Business.Tests.Engine.Workers
{
    /// <summary>
    /// The worker asks for the step's action and reports a refusal. How a PC is locked or shut down
    /// is the port's, and tested there.
    /// </summary>
    public sealed class SystemActionStepWorkerTests
    {
        private readonly FakeSystemActionService _system = new FakeSystemActionService();

        private async Task<ExecutionStep> ExecuteAsync(SystemActionTypeEnum action)
        {
            FlowStep step = new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.SYSTEM_ACTION, SystemActionType = action, WaitForMilliseconds = 90_000 };

            return await new SystemActionStepWorker(_system).ExecuteAsync(step, WorkerMemory.For(step), Ct);
        }

        [Theory]
        [InlineData(SystemActionTypeEnum.LOCK_WORKSTATION, "lock")]
        [InlineData(SystemActionTypeEnum.SLEEP_PC, "sleep")]
        [InlineData(SystemActionTypeEnum.SHUTDOWN_IN, "shut down in 90s")]
        [InlineData(SystemActionTypeEnum.CANCEL_SHUTDOWN, "cancel the shutdown")]
        public async Task The_PC_is_asked_for_the_step_s_action_and_nothing_else(SystemActionTypeEnum action, string asked)
        {
            ExecutionStep result = await ExecuteAsync(action);

            _system.Asked.ShouldBe([asked]);
            result.Outcome.ShouldBe(StepOutcomeEnum.SUCCESS);
        }

        // Not an error, which would end the execution.
        [Fact]
        public async Task An_action_the_system_refuses_is_a_failure_saying_why()
        {
            _system.WhyNot = "A system shutdown has already been scheduled.";

            foreach (SystemActionTypeEnum action in Enum.GetValues<SystemActionTypeEnum>())
            {
                ExecutionStep result = await ExecuteAsync(action);

                (result.Outcome, result.Message).ShouldBe((StepOutcomeEnum.FAILURE, "A system shutdown has already been scheduled."), action.ToString());
            }
        }
    }
}
