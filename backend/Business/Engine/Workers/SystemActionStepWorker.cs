using Business.Engine.Memory;
using Core.Ports;
using Core.Models.Database;

namespace Business.Engine.Workers
{
    public class SystemActionStepWorker : IStepWorker
    {
        private readonly ISystemActionService _systemActionService;

        public SystemActionStepWorker(ISystemActionService systemActionService)
        {
            _systemActionService = systemActionService;
        }

        public Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            _systemActionService.Run(step.SystemActionType);
            return Task.FromResult(ExecutionStep.Success());
        }
    }
}
