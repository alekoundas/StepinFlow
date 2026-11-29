using Business.Engine;
using Core.Models.Dtos;


namespace Transport.Ipc.Handlers.Execution
{
    /// <summary>
    /// Read on mount. The engine outlives the page, so an execution started before you navigated away is
    /// still going, and the page has to find that out rather than assume it is idle.
    /// </summary>
    public class GetExecutionStateHandler
    {
        private readonly IExecutionEngine _executionEngine;

        public GetExecutionStateHandler(IExecutionEngine executionEngine)
        {
            _executionEngine = executionEngine;
        }

        public Task<ResultDto<ExecutionStateDto>> HandleAsync(CancellationToken ct)
        {
            ExecutionStateDto dto = new ExecutionStateDto
            {
                State = _executionEngine.State,
                IsExecuting = _executionEngine.IsExecuting,
                ExecutionId = _executionEngine.ExecutionId,
                FlowId = _executionEngine.FlowId,
                StepCount = _executionEngine.StepCount,
            };

            return Task.FromResult(ResultDto<ExecutionStateDto>.Success(dto));
        }
    }
}
