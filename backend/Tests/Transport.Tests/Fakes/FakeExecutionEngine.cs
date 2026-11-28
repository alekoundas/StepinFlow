using Business.Executions;
using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests.Fakes
{
    /// <summary>Records whether it was asked to start, and starts nothing. Says an execution is going, and what it uses, as a test sets it.</summary>
    public sealed class FakeExecutionEngine : IExecutionEngine
    {
        public bool WasStarted { get; private set; }

        public RunStateEnum State { get; } = RunStateEnum.FINISHED;
        public int ExecutionId { get; set; } = 1;
        public int FlowId { get; private set; }
        public bool IsRunning { get; set; }

        /// <summary>The flows the execution going now uses, its own among them.</summary>
        public HashSet<int> ExecutingFlowIds { get; } = new HashSet<int>();
        public int StepCount { get; }
        public Task Completion { get; } = Task.CompletedTask;

        public Task<int> StartAsync(ExecutionStartDto dto, CancellationToken ct)
        {
            WasStarted = true;
            FlowId = dto.FlowId;
            return Task.FromResult(ExecutionId);
        }

        public void Stop()
        {
        }

        public void Pause()
        {
        }

        public void Continue()
        {
        }

        public void StepInto()
        {
        }

        public void StepOver()
        {
        }

        public void SetBreakpoints(IEnumerable<int> flowStepIds)
        {
        }

        public bool IsExecuting(int flowId)
        {
            return IsRunning && ExecutingFlowIds.Contains(flowId);
        }
    }
}
