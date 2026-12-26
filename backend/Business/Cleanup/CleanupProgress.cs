using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Business.Cleanup
{
    /// <summary>
    /// Where the cleanup going now is: kept for Home's status, and broadcast as the cleaners move on.
    /// </summary>
    internal sealed class CleanupProgress
    {
        private static readonly TimeSpan REPORT_EVERY = TimeSpan.FromMilliseconds(250);

        private readonly IIpcBroadcastService _broadcast;
        private readonly TimeProvider _timeProvider;
        private volatile CleanupProgressDto? _current;
        private long _reportedAt;

        public CleanupProgress(IIpcBroadcastService broadcast, TimeProvider timeProvider)
        {
            _broadcast = broadcast;
            _timeProvider = timeProvider;
        }

        /// <summary>Null when no cleanup is going.</summary>
        public CleanupProgressDto? Current
        {
            get { return _current; }
        }


        // ================================================================
        // Public methods
        // ================================================================

        public ValueTask BeginAsync(CleanupStageEnum stage, long total)
        {
            CleanupProgressDto progress = new CleanupProgressDto { Stage = stage, Total = total };
            _current = progress;
            _reportedAt = _timeProvider.GetTimestamp();

            return _broadcast.SendAsync(BroadcastTypeEnum.CLEANUP_PROGRESS, progress);
        }

        /// <summary>Broadcast a few times a second at most: a chunk takes a few milliseconds.</summary>
        public ValueTask ReportAsync(CleanupStageEnum stage, long done, long total)
        {
            CleanupProgressDto progress = new CleanupProgressDto { Stage = stage, Done = done, Total = total };
            _current = progress;

            if (done < total && _timeProvider.GetElapsedTime(_reportedAt) < REPORT_EVERY)
                return ValueTask.CompletedTask;

            _reportedAt = _timeProvider.GetTimestamp();
            return _broadcast.SendAsync(BroadcastTypeEnum.CLEANUP_PROGRESS, progress);
        }

        public ValueTask EndAsync(CleanupStageEnum stage, string error)
        {
            _current = null;
            return _broadcast.SendAsync(BroadcastTypeEnum.CLEANUP_PROGRESS, new CleanupProgressDto { Stage = stage, IsDone = true, Error = error });
        }
    }
}
