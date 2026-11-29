using Core.Models.Dtos;

namespace Business.Engine
{
    public interface IExecutionEngine
    {
        bool IsExecuting { get; }
        Task Completion { get; }

        Task<int> StartAsync(ExecutionStartDto dto, CancellationToken ct);
        ExecutionStateDto GetState();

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
