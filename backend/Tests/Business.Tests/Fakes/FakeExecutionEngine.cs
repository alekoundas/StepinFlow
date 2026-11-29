using Business.Engine;
using Core.Enums;
using Core.Models.Dtos;

namespace Business.Tests.Fakes
{
    /// <summary>Whether a flow is executing, and which debugger commands it was given.</summary>
    public sealed class FakeExecutionEngine : IExecutionEngine
    {
        public bool IsExecuting { get; set; }

        public List<string> Commands { get; } = new List<string>();

        /// <summary>The flows the execution going now uses, its own among them.</summary>
        public HashSet<int> ExecutingFlowIds { get; } = new HashSet<int>();

        public Task Completion
        {
            get { return Task.CompletedTask; }
        }

        public Task<int> StartAsync(ExecutionStartDto dto, CancellationToken ct)
        {
            throw new NotImplementedException();
        }

        public ExecutionStateDto GetState()
        {
            return new ExecutionStateDto
            {
                State = IsExecuting ? EngineStateEnum.EXECUTING : EngineStateEnum.FINISHED,
                IsExecuting = IsExecuting,
            };
        }

        public bool Stop()
        {
            Commands.Add(nameof(Stop));
            return true;
        }

        public bool Pause()
        {
            Commands.Add(nameof(Pause));
            return true;
        }

        public bool Continue()
        {
            Commands.Add(nameof(Continue));
            return true;
        }

        public bool StepInto()
        {
            Commands.Add(nameof(StepInto));
            return true;
        }

        public bool StepOver()
        {
            Commands.Add(nameof(StepOver));
            return true;
        }

        public void SetBreakpoints(IEnumerable<int> flowStepIds)
        {
            throw new NotImplementedException();
        }

        public bool IsExecutingFlow(int flowId)
        {
            return IsExecuting && ExecutingFlowIds.Contains(flowId);
        }
    }
}
