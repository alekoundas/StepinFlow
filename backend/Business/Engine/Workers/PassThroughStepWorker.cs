using Business.Engine.Memory;
using Core.Enums;
using Core.Models.Database;

namespace Business.Engine.Workers
{
    /// <summary>
    /// For the step types that only exist to shape the tree - Success, Failure, Loop, Break, Sub-Flow
    /// and the stage marker. The walker does the work; there is nothing to perform.
    /// </summary>
    internal class PassThroughStepWorker : IStepWorker
    {
        public Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            // Says which step it left, so the execution reads without opening the flow.
            if (step.FlowStepType == FlowStepTypeEnum.BREAK && step.FlowStepReferenceId is int targetId && memory.StepsById.TryGetValue(targetId, out FlowStep? target))
                return Task.FromResult(ExecutionStep.Success(message: $"Broke out of \"{target.Name}\"."));

            return Task.FromResult(ExecutionStep.Success());
        }
    }
}
