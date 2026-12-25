using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.Database;
using Tests.Shared;
using Transport.Ipc.Handlers.Execution;
using static Tests.Shared.TestToken;

namespace Transport.Tests.Execution
{
    /// <summary>
    /// A deleted execution is gone from every page at once. There is no query filter doing it, so
    /// each read that shows executions says so itself, and each is checked here: one flow, one
    /// execution kept and one deleted, both with a step.
    /// </summary>
    public sealed class DeletedExecutionReadsTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly int _flowId;
        private readonly int _keptId;
        private readonly int _deletedId;

        public DeletedExecutionReadsTests()
        {
            _flowId = _database.SaveFlow(new Flow { Name = "Firestone" });
            _keptId = _database.SaveExecution(
                new Core.Models.Database.Execution { FlowId = _flowId, Status = ExecutionStatusEnum.COMPLETED },
                new ExecutionStep { Name = "Claim", FlowStepType = FlowStepTypeEnum.WAIT });
            _deletedId = _database.SaveExecution(
                new Core.Models.Database.Execution { FlowId = _flowId, Status = ExecutionStatusEnum.FAILED, IsDeleted = true },
                new ExecutionStep { Name = "Claim", FlowStepType = FlowStepTypeEnum.WAIT });
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        [Fact]
        public async Task The_flows_list_of_executions_leaves_it_out()
        {
            ResultDto<List<ExecutionDto>> list = await new GetExecutionListHandler(_database).HandleAsync(_flowId, Ct);

            list.Data!.Select(x => x.Id).ShouldBe([_keptId]);
        }

        [Fact]
        public async Task It_cannot_be_opened()
        {
            ResultDto<ExecutionDto> deleted = await new GetExecutionHandler(_database).HandleAsync(_deletedId, Ct);
            ResultDto<ExecutionDto> kept = await new GetExecutionHandler(_database).HandleAsync(_keptId, Ct);

            deleted.IsSuccess.ShouldBeFalse();
            kept.IsSuccess.ShouldBeTrue();
        }

        [Fact]
        public async Task Its_steps_are_not_read_back()
        {
            ExecutionStepRangeDto range = new ExecutionStepRangeDto { ExecutionId = _deletedId, FirstSequence = 0, LastSequence = 10 };

            ResultDto<List<ExecutionStepDto>> steps = await new GetExecutionStepsHandler(_database).HandleAsync(range, Ct);

            steps.Data!.ShouldBeEmpty();
        }

        [Fact]
        public async Task The_feed_leaves_it_out()
        {
            ResultDto<List<ExecutionFeedItemDto>> feed = await new GetExecutionFeedHandler(_database).HandleAsync(new ExecutionFeedRequestDto(), Ct);

            feed.Data!.Select(x => x.Id).ShouldBe([_keptId]);
        }

        [Fact]
        public async Task The_stats_do_not_count_it()
        {
            ResultDto<ExecutionStatsDto> stats = await new GetExecutionStatsHandler(_database, TimeProvider.System).HandleAsync(new ExecutionStatsRequestDto(), Ct);

            stats.Data!.Total.ShouldBe(1);
            stats.Data.Failed.ShouldBe(0);
        }

        [Fact]
        public async Task The_flows_summary_does_not_count_it()
        {
            ResultDto<List<FlowExecutionSummaryDto>> summaries = await new GetFlowExecutionSummariesHandler(_database).HandleAsync(Ct);

            FlowExecutionSummaryDto summary = summaries.Data!.Single(x => x.FlowId == _flowId);
            summary.ExecutionCount.ShouldBe(1);
            summary.LastStatus.ShouldBe(ExecutionStatusEnum.COMPLETED);
        }
    }
}
