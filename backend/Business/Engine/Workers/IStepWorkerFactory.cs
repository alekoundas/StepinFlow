using Core.Enums;

namespace Business.Engine.Workers
{
    internal interface IStepWorkerFactory
    {
        IStepWorker GetWorker(FlowStepTypeEnum flowStepType);
    }
}
