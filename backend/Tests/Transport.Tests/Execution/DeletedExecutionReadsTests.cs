using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.Database;
using DataAccess;
using Transport.Ipc.Handlers.Execution;
using Transport.Tests.Fakes;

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
            using AppDbContext db = _database.CreateDbContext();

            Flow flow = new Flow { Name = "Firestone", PublicId = Guid.NewGuid() };
            db.Flows.Add(flow);
            db.SaveChanges();

            Core.Models.Database.Execution kept = new Core.Models.Database.Execution { FlowId = flow.Id, Status = ExecutionStatusEnum.COMPLETED };
            Core.Models.Database.Execution deleted = new Core.Models.Database.Execution { FlowId = flow.Id, Status = ExecutionStatusEnum.FAILED, IsDeleted = true };
            db.Executions.AddRange(kept, deleted);
            db.SaveChanges();

            db.ExecutionSteps.Add(new ExecutionStep { ExecutionId = kept.Id, Sequence = 1, Name = "Claim", FlowStepType = FlowStepTypeEnum.WAIT });
            db.ExecutionSteps.Add(new ExecutionStep { ExecutionId = deleted.Id, Sequence = 1, Name = "Claim", FlowStepType = FlowStepTypeEnum.WAIT });
            db.SaveChanges();

            _flowId = flow.Id;
            _keptId = kept.Id;
            _deletedId = deleted.Id;
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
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
