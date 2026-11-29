using System.Drawing;

using Business.Engine.Memory;
using Business.Tests.Fakes;
using Core.Models.Database;
using Core.Ports;

namespace Business.Tests.Engine.Workers
{
    /// <summary>
    /// The real execution memory, with the flow's steps in it and nothing executed yet. Screenshots
    /// are not kept, so it never needs the screenshot service.
    /// </summary>
    public static class WorkerMemory
    {
        public static EngineMemory For(params FlowStep[] steps)
        {
            return WithInputs(new Dictionary<string, string>(), steps);
        }

        public static EngineMemory WithInputs(IReadOnlyDictionary<string, string> inputValues, params FlowStep[] steps)
        {
            EngineMemory memory = new EngineMemory(new FakeScreenshotService(), TimeProvider.System);
            memory.Reset(steps.ToDictionary(x => x.Id), inputValues, keepsScreenshots: false);
            return memory;
        }

        /// <summary>An execution keeping images, its screenshots encoded by the service given.</summary>
        public static EngineMemory KeepingScreenshots(IScreenshotService screenshots, params FlowStep[] steps)
        {
            EngineMemory memory = new EngineMemory(screenshots, TimeProvider.System);
            memory.Reset(steps.ToDictionary(x => x.Id), new Dictionary<string, string>(), keepsScreenshots: true);
            return memory;
        }

        // What an earlier step left behind, as the walker would have recorded it.
        public static void Executed(EngineMemory memory, FlowStep step, string? value = null, Point? location = null)
        {
            ExecutionStep result = ExecutionStep.Success(location);
            result.Value = value;
            memory.RecordExecutionStep(step.Id, result);
        }
    }
}
