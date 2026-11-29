using Core.Enums;

namespace Business.Engine.Workers
{
    public interface IStepWorkerFactory
    {
        IStepWorker GetWorker(FlowStepTypeEnum flowStepType);
    }
}
