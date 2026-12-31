namespace Core.Models.Dtos
{
    public class ExtractSubFlowDto
    {
        public int FlowStepId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class ExtractSubFlowResultDto
    {
        public int SubFlowId { get; set; }

        /// <summary>The SUB_FLOW step left in its place, to select once the tree reloads.</summary>
        public int FlowStepId { get; set; }

        public int MovedCount { get; set; }
    }
}
