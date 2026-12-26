using Business.Engine.Memory;
using Core.Models.Business;
using Core.Models.Database;

namespace Business.Engine.Workers
{
    /// <summary>
    /// Ends the execution and stamps its verdict.
    ///
    /// The step itself only says what the verdict was: the engine latches it, and the walker drops
    /// everything still pending and goes on with this step's children. It is a step rather than a
    /// flag so that the cleanup under it - log out, empty the basket, notify - is visible in the
    /// flow, in the order it happens.
    /// </summary>
    internal class EndExecutionStepWorker : IStepWorker
    {
        public Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(step.Message))
            {
                string fallback = step.EndExecutionAsSuccess ? "Execution ended as a pass." : "Execution ended as a failure.";

                return Task.FromResult(ExecutionStep.Success(message: fallback));
            }

            VariableTranslationResult message = memory.TranslateVariables(step.Message);

            return Task.FromResult(ExecutionStep.Success(message: message.Text));
        }
    }
}
