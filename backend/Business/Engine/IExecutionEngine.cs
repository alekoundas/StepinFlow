using Core.Enums;
using Core.Models.Dtos;

namespace Business.Engine
{
    public interface IExecutionEngine
    {
        EngineStateEnum State { get; }
        int ExecutionId { get; }
        int FlowId { get; }
        bool IsExecuting { get; }
        int StepCount { get; }
        Task Completion { get; }

        Task<int> StartAsync(ExecutionStartDto dto, CancellationToken ct);

        // Each is refused, false, in a state its button on the execution page is off in.
        bool Stop();
        bool Pause();
        bool Continue();
        bool StepInto();
        bool StepOver();
        void SetBreakpoints(IEnumerable<int> flowStepIds);

        bool IsExecutingFlow(int flowId);
    }
}
