using Business.Engine;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    internal class SetExecutionBreakpointsHandler
    {
        private readonly IExecutionEngine _executionEngine;

        public SetExecutionBreakpointsHandler(IExecutionEngine executionEngine)
        {
            _executionEngine = executionEngine;
        }

        public Task<ResultDto<bool>> HandleAsync(List<int> flowStepIds, CancellationToken ct)
        {
            if (!_executionEngine.IsExecuting)
                return Task.FromResult(ResultDto<bool>.Failure("Nothing is executing."));

            _executionEngine.SetBreakpoints(flowStepIds);
            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
