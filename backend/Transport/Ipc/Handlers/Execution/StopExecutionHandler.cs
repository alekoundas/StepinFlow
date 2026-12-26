using Business.Engine;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    internal class StopExecutionHandler
    {
        private readonly IExecutionEngine _executionEngine;

        public StopExecutionHandler(IExecutionEngine executionEngine)
        {
            _executionEngine = executionEngine;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (!_executionEngine.IsExecuting)
                return Task.FromResult(ResultDto<bool>.Failure("Nothing is executing."));

            return Task.FromResult(ResultDto<bool>.Success(_executionEngine.Stop()));
        }
    }
}
