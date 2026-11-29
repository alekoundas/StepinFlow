using Business.Engine.Memory;
using Core.Models.Database;

namespace Business.Engine.Workers
{
    public interface IStepWorker
    {
        Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct);
    }
}
