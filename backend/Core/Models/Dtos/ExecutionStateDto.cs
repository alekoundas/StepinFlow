using Core.Enums;

namespace Core.Models.Dtos
{
    /// <summary>
    /// What the engine is doing right now. Read when the page mounts, so navigating away and back
    /// picks an execution up where it is rather than showing an idle screen over an executing flow.
    /// </summary>
    public class ExecutionStateDto
    {
        public EngineStateEnum State { get; set; }
        public bool IsExecuting { get; set; }

        public int ExecutionId { get; set; }
        public int FlowId { get; set; }

        /// <summary>The steps executed so far. The broadcast adds each one after that.</summary>
        public int StepCount { get; set; }
    }
}
