using Business.Engine.Workers;
using Core.Enums;
using Core.Models.Database;
using static Business.Tests.TestToken;

namespace Business.Tests.Engine.Workers
{
    /// <summary>
    /// The worker for the step types the walker handles itself - LOOP, BREAK, SUB_FLOW, SUCCESS,
    /// FAILURE, STAGE_MARKER. It exists so those types have something to execute, and it does nothing.
    ///
    /// It is no fallback: the factory's switch names every type, so a new one nobody mapped is a
    /// build error rather than a step that quietly passes.
    /// </summary>
    public sealed class PassThroughStepWorkerTests
    {
        [Fact]
        public async Task A_structural_step_passes_and_does_nothing()
        {
            FlowStep loop = new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.LOOP };

            ExecutionStep result = await new PassThroughStepWorker().ExecuteAsync(loop, WorkerMemory.For(loop), Ct);

            result.Outcome.ShouldBe(StepOutcomeEnum.SUCCESS);
        }

        [Fact]
        public async Task A_break_says_which_step_it_left()
        {
            FlowStep loop = new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry login" };
            FlowStep leave = new FlowStep { Id = 2, FlowStepType = FlowStepTypeEnum.BREAK, ParentFlowStepId = 1, FlowStepReferenceId = 1 };

            ExecutionStep result = await new PassThroughStepWorker().ExecuteAsync(leave, WorkerMemory.For(loop, leave), Ct);

            result.Message.ShouldBe(@"Broke out of ""Retry login"".");
        }
    }
}
