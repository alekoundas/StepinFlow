using Business.Cleanup;
using Core.Enums;
using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;
using Tests.Shared.Fakes;

namespace Business.Tests.Cleanup
{
    /// <summary>Where a cleanup is: always known here, and told a few times a second at most.</summary>
    public sealed class CleanupProgressTests
    {
        private const CleanupStageEnum STAGE = CleanupStageEnum.EXECUTIONS;

        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();
        private readonly FakeTimeProvider _clock = new FakeTimeProvider();
        private readonly CleanupProgress _progress;

        public CleanupProgressTests()
        {
            _progress = new CleanupProgress(_broadcast, _clock);
        }

        private List<(CleanupStageEnum Stage, long Done, long Total, bool IsDone, string Error)> Told()
        {
            _broadcast.Sent.ShouldAllBe(x => x.Type == BroadcastTypeEnum.CLEANUP_PROGRESS);

            return _broadcast.Sent.Select(x => (CleanupProgressDto)x.Payload!).Select(x => (x.Stage, x.Done, x.Total, x.IsDone, x.Error)).ToList();
        }

        [Fact]
        public async Task A_stage_is_told_as_it_begins_and_as_the_cleanup_ends()
        {
            _progress.Current.ShouldBeNull();

            await _progress.BeginAsync(CleanupStageEnum.FLOWS, 12);
            CleanupProgressDto current = _progress.Current.ShouldNotBeNull();
            (current.Stage, current.Done, current.Total, current.IsDone).ShouldBe((CleanupStageEnum.FLOWS, 0, 12, false));

            await _progress.EndAsync(CleanupStageEnum.FLOWS, "database is locked");
            _progress.Current.ShouldBeNull();

            Told().ShouldBe([(CleanupStageEnum.FLOWS, 0, 12, false, ""), (CleanupStageEnum.FLOWS, 0, 0, true, "database is locked")]);
        }

        // Counted from the last one told, not from the last one that came.
        [Fact]
        public async Task A_report_is_told_a_quarter_of_a_second_after_the_last_one_told()
        {
            await _progress.BeginAsync(STAGE, 100);
            _clock.Advance(TimeSpan.FromMilliseconds(249));
            await _progress.ReportAsync(STAGE, 10, 100);
            _progress.Current!.Done.ShouldBe(10);
            _clock.Advance(TimeSpan.FromMilliseconds(1));
            await _progress.ReportAsync(STAGE, 20, 100);
            _clock.Advance(TimeSpan.FromMilliseconds(249));
            await _progress.ReportAsync(STAGE, 30, 100);
            _clock.Advance(TimeSpan.FromMilliseconds(1));
            await _progress.ReportAsync(STAGE, 40, 100);

            Told().ShouldBe([(STAGE, 0, 100, false, ""), (STAGE, 20, 100, false, ""), (STAGE, 40, 100, false, "")]);
        }

        // Or Home would stop a little short of the end.
        [Fact]
        public async Task The_last_report_of_a_stage_is_told_at_once()
        {
            await _progress.BeginAsync(STAGE, 100);
            await _progress.ReportAsync(STAGE, 99, 100);
            await _progress.ReportAsync(STAGE, 100, 100);

            Told().ShouldBe([(STAGE, 0, 100, false, ""), (STAGE, 100, 100, false, "")]);
            _progress.Current!.Done.ShouldBe(100);
        }
    }
}
