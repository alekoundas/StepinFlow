using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos.Database;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Every flow with how its executions went, for Home, the flows and the executions page.</summary>
    public sealed class GetFlowExecutionSummariesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<List<FlowExecutionSummaryDto>> SummariesAsync()
        {
            return _app.CallAsync<List<FlowExecutionSummaryDto>>("Execution.getFlowSummaries");
        }

        [Fact]
        public async Task Every_flow_comes_by_name_and_one_never_executed_says_so()
        {
            int login = _app.Database.SaveFlow(new Flow { Name = "Login" });
            _app.Database.SaveFlow(new Flow { Name = "Buy", IsSubFlow = true });
            _app.Database.SaveFlow(new Flow { Name = "On another branch", IsHidden = true });
            _app.Database.SaveExecution(new Execution { FlowId = login, Status = ExecutionStatusEnum.STOPPED });

            List<FlowExecutionSummaryDto> summaries = await SummariesAsync();

            summaries.Select(x => (x.FlowName, x.IsSubFlow, x.ExecutionCount, x.LastStatus)).ShouldBe([("Buy", true, 0, null), ("Login", false, 1, ExecutionStatusEnum.STOPPED)]);
            summaries.Select(x => x.LastExecutedOn == null).ShouldBe([true, false]);
        }

        // Without a zone it goes out without one, and the page reads it as local time.
        [Fact]
        public async Task Its_last_execution_is_marked_as_utc()
        {
            _app.Database.SaveExecution(new Execution { FlowId = _app.Database.SaveFlow(new Flow { Name = "Login" }) });

            (await SummariesAsync()).ShouldHaveSingleItem().LastExecutedOn?.Kind.ShouldBe(DateTimeKind.Utc);
        }

        // Drawn as bars from left to right.
        [Fact]
        public async Task Its_last_ten_outcomes_come_oldest_first_and_a_deleted_execution_counts_for_nothing()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Login" });
            ExecutionStatusEnum[] outcomes = [ExecutionStatusEnum.FAILED, ExecutionStatusEnum.ERRORED, .. Enumerable.Repeat(ExecutionStatusEnum.COMPLETED, 9)];
            List<int> ids = outcomes.Select(x => _app.Database.SaveExecution(new Execution { FlowId = flowId, Status = x })).ToList();

            FlowExecutionSummaryDto summary = (await SummariesAsync()).ShouldHaveSingleItem();
            await _app.DoAsync("Execution.delete", ids[0]);
            FlowExecutionSummaryDto after = (await SummariesAsync()).ShouldHaveSingleItem();

            (summary.ExecutionCount, summary.CompletedCount, summary.FailedCount).ShouldBe((11, 9, 2));
            summary.RecentOutcomes.ShouldBe(outcomes.Skip(1));
            (after.ExecutionCount, after.CompletedCount, after.FailedCount).ShouldBe((10, 9, 1));
        }
    }
}
