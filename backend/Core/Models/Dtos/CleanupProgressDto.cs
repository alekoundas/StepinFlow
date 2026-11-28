using Core.Enums;

namespace Core.Models.Dtos
{
    /// <summary>
    /// How a cleanup is going, sent as it works. Done and Total count the stage's own work: steps,
    /// then flows, then pages.
    /// </summary>
    public class CleanupProgressDto
    {
        public CleanupStageEnum Stage { get; set; }
        public long Done { get; set; }
        public long Total { get; set; }

        public bool IsDone { get; set; }
        public string Error { get; set; } = string.Empty;
    }
}
