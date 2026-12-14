using Business.Engine;
using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests.Fakes
{
    /// <summary>Records whether it was asked to start or stop, and starts nothing. Says an execution is going, and what it uses, as a test sets it.</summary>
    public sealed class FakeExecutionEngine : IExecutionEngine
    {
        public bool WasStarted { get; private set; }
        public bool WasStopped { get; private set; }

        public int ExecutionId { get; set; } = 1;
        public int StartedFlowId { get; private set; }
        public bool IsExecuting { get; set; }

        /// <summary>The flows the execution going now uses, its own among them.</summary>
        public HashSet<int> ExecutingFlowIds { get; } = new HashSet<int>();
        public Task Completion { get; } = Task.CompletedTask;

        public Task<int> StartAsync(ExecutionStartDto dto, CancellationToken ct)
        {
            WasStarted = true;
            StartedFlowId = dto.FlowId;
            return Task.FromResult(ExecutionId);
        }

        public ExecutionStateDto GetState()
        {
            return new ExecutionStateDto
            {
                State = IsExecuting ? EngineStateEnum.EXECUTING : EngineStateEnum.FINISHED,
                IsExecuting = IsExecuting,
                ExecutionId = ExecutionId,
                FlowId = StartedFlowId,
            };
        }

        public bool Stop()
        {
            WasStopped = true;
            return false;
        }

        public bool Pause()
        {
            return false;
        }

        public bool Continue()
        {
            return false;
        }

        public bool StepInto()
        {
            return false;
        }

        public bool StepOver()
        {
            return false;
        }

        public void SetBreakpoints(IEnumerable<int> flowStepIds)
        {
        }

        public bool IsExecutingFlow(int flowId)
        {
            return IsExecuting && ExecutingFlowIds.Contains(flowId);
        }
    }
}
