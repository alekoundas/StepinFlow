namespace Core.Models.Dtos
{
    /// <summary>
    /// The flow to copy, and the name and description the copy takes.
    /// </summary>
    public class CloneFlowDto
    {
        public int FlowId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }
}
