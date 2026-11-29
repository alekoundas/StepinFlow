using Business.Engine;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// A debugger command from the execution page. The engine decides whether it applies: false when
    /// it arrived in a state its button is off in, such as a Pause landing as the execution ends.
    /// </summary>
    public abstract class ExecutionCommandHandler
    {
        private readonly IExecutionEngine _executionEngine;

        protected ExecutionCommandHandler(IExecutionEngine executionEngine)
        {
            _executionEngine = executionEngine;
        }

        protected Task<ResultDto<bool>> Apply(Func<IExecutionEngine, bool> command)
        {
            if (!_executionEngine.IsExecuting)
                return Task.FromResult(ResultDto<bool>.Failure("Nothing is executing."));

            return Task.FromResult(ResultDto<bool>.Success(command(_executionEngine)));
        }
    }
}
