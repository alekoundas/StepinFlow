using Business.Engine.Memory;
using Core.Enums;
using Core.Ports;
using Core.Models.Database;

namespace Business.Engine.Workers
{
    /// <summary>
    /// Locks, sleeps or shuts down the PC. One the system refuses is a Failure saying why, and the
    /// flow carries on: the step has no branch to take.
    /// </summary>
    internal class SystemActionStepWorker : IStepWorker
    {
        private readonly ISystemActionService _systemActionService;

        public SystemActionStepWorker(ISystemActionService systemActionService)
        {
            _systemActionService = systemActionService;
        }

        public async Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            string? whyNot;

            switch (step.SystemActionType)
            {
                case SystemActionTypeEnum.LOCK_WORKSTATION:
                    whyNot = await _systemActionService.LockAsync(ct);
                    break;

                case SystemActionTypeEnum.SLEEP_PC:
                    whyNot = await _systemActionService.SleepAsync(ct);
                    break;

                case SystemActionTypeEnum.SHUTDOWN_IN:
                    whyNot = await _systemActionService.ScheduleShutdownAsync(TimeSpan.FromMilliseconds(step.WaitForMilliseconds), ct);
                    break;

                case SystemActionTypeEnum.CANCEL_SHUTDOWN:
                    whyNot = await _systemActionService.CancelShutdownAsync(ct);
                    break;

                default:
                    throw new NotSupportedException($"{step.SystemActionType} is not a system action.");
            }

            if (whyNot != null)
                return ExecutionStep.Failure(whyNot);

            return ExecutionStep.Success();
        }
    }
}
