namespace Core.Models.Dtos
{
    /// <summary>What the deletes left for the cleanup, and how a cleanup going now is doing.</summary>
    public class CleanupStatusDto
    {
        public int ExecutionCount { get; set; }
        public int FlowCount { get; set; }

        /// <summary>
        /// About what cleaning up gives back: the deleted steps' share of the database, their
        /// screenshots, and the pages already free.
        /// </summary>
        public long Bytes { get; set; }

        /// <summary>Enough to show the card on Home for.</summary>
        public bool IsWorthCleaning { get; set; }

        /// <summary>Null while none is going.</summary>
        public CleanupProgressDto? Progress { get; set; }
    }
}
