using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The executions page's tiles.</summary>
    public sealed class GetExecutionStatsHandlerTests : IAsyncDisposable
    {
        private static readonly DateTime NOW = new DateTime(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc);

        private readonly TestApp _app = new TestApp(new FakeTimeProvider(NOW));
        private readonly int _login;

        public GetExecutionStatsHandlerTests()
        {
            _login = _app.Database.SaveFlow(new Flow { Name = "Login" });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<ExecutionStatsDto> StatsAsync(ExecutionStatsRequestDto? request = null)
        {
            return _app.CallAsync<ExecutionStatsDto>("Execution.getStats", request ?? new ExecutionStatsRequestDto());
        }

        private int Execution(ExecutionStatusEnum status, double daysAgo = 1, double? seconds = null, int? flowId = null)
        {
            DateTime createdOn = NOW.AddDays(-daysAgo);
            DateTime? completedAt = seconds == null ? null : createdOn.AddSeconds(seconds.Value);

            return _app.Database.SaveExecution(new Execution { FlowId = flowId ?? _login, Status = status, CreatedOn = createdOn, CompletedAt = completedAt });
        }

        [Fact]
        public async Task Executions_are_counted_by_how_they_ended()
        {
            Execution(ExecutionStatusEnum.COMPLETED);
            Execution(ExecutionStatusEnum.COMPLETED);
            Execution(ExecutionStatusEnum.FAILED);
            Execution(ExecutionStatusEnum.FAILED);
            Execution(ExecutionStatusEnum.FAILED);
            Execution(ExecutionStatusEnum.ERRORED);
            Execution(ExecutionStatusEnum.STOPPED);
            Execution(ExecutionStatusEnum.ABANDONED);
            Execution(ExecutionStatusEnum.INCONCLUSIVE);
            Execution(ExecutionStatusEnum.RUNNING);

            ExecutionStatsDto stats = await StatsAsync();

            FormFields.Of(stats, "LastFailureOn").ShouldBe([
                "Total: 10", "Executing: 1", "Completed: 2", "Failed: 3", "Errored: 1", "Inconclusive: 1", "Stopped: 1", "Abandoned: 1", "UsualDurationMilliseconds: ",
            ]);
        }

        [Fact]
        public async Task The_last_days_leave_older_executions_out()
        {
            Execution(ExecutionStatusEnum.COMPLETED, daysAgo: 7);
            Execution(ExecutionStatusEnum.FAILED, daysAgo: 7.01);

            ExecutionStatsDto stats = await StatsAsync(new ExecutionStatsRequestDto { Days = 7 });

            (stats.Total, stats.Completed, stats.LastFailureOn).ShouldBe((1, 1, null));
        }

        [Fact]
        public async Task One_flow_can_be_asked_for_and_a_hidden_one_or_a_deleted_execution_never_counts()
        {
            int price = _app.Database.SaveFlow(new Flow { Name = "Price" });
            int hidden = _app.Database.SaveFlow(new Flow { Name = "On another branch", IsHidden = true });
            Execution(ExecutionStatusEnum.COMPLETED);
            Execution(ExecutionStatusEnum.COMPLETED, flowId: price);
            Execution(ExecutionStatusEnum.STOPPED, flowId: price);
            Execution(ExecutionStatusEnum.COMPLETED, flowId: hidden);
            await _app.DoAsync("Execution.delete", Execution(ExecutionStatusEnum.FAILED));

            (await StatsAsync()).Total.ShouldBe(3);
            (await StatsAsync(new ExecutionStatsRequestDto { FlowId = price })).Total.ShouldBe(2);
        }

        // One left waiting all night would drag a mean for weeks.
        [Fact]
        public async Task The_usual_time_is_the_median_of_the_completed_ones()
        {
            Execution(ExecutionStatusEnum.COMPLETED, seconds: 3600);
            Execution(ExecutionStatusEnum.COMPLETED, seconds: 10);
            Execution(ExecutionStatusEnum.COMPLETED, seconds: 12);
            Execution(ExecutionStatusEnum.STOPPED, seconds: 50_000);
            (await StatsAsync()).UsualDurationMilliseconds.ShouldBe(12_000);

            Execution(ExecutionStatusEnum.COMPLETED, seconds: 15);
            (await StatsAsync()).UsualDurationMilliseconds.ShouldBe(13_500);
        }

        [Fact]
        public async Task The_last_failure_is_the_newest_failed_or_errored_one()
        {
            Execution(ExecutionStatusEnum.FAILED, daysAgo: 3);
            Execution(ExecutionStatusEnum.ERRORED, daysAgo: 2);
            Execution(ExecutionStatusEnum.COMPLETED);

            DateTime last = (await StatsAsync()).LastFailureOn.ShouldNotBeNull();

            (last, last.Kind).ShouldBe((NOW.AddDays(-2), DateTimeKind.Utc));
        }
    }
}
