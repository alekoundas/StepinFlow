using Business.Ai.Tools;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Database;
using DataAccess;

namespace Business.Tests.Ai
{
    /// <summary>
    /// The model sees the executions the pages see. There is no query filter doing it, so each tool
    /// that reads executions leaves a deleted one out itself: one flow, one execution kept and one
    /// deleted, both with a step.
    /// </summary>
    public sealed class DbQueryToolsTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly DbQueryTools _tools;
        private readonly int _flowId;
        private readonly int _keptId;
        private readonly int _deletedId;

        public DbQueryToolsTests()
        {
            _tools = new DbQueryTools(_database, canSendScreenData: false);

            using AppDbContext db = _database.CreateDbContext();

            Flow flow = new Flow { Name = "Firestone", PublicId = Guid.NewGuid() };
            db.Flows.Add(flow);
            db.SaveChanges();

            Execution kept = new Execution { FlowId = flow.Id, Status = ExecutionStatusEnum.COMPLETED };
            Execution deleted = new Execution { FlowId = flow.Id, Status = ExecutionStatusEnum.FAILED, IsDeleted = true };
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

        [Fact]
        public async Task The_executions_leave_a_deleted_one_out()
        {
            IReadOnlyList<DbQueryTools.ExecutionSummary> executions = await _tools.GetExecutions(0);
            IReadOnlyList<DbQueryTools.ExecutionSummary> flowExecutions = await _tools.GetExecutions(_flowId);

            executions.Select(x => x.Id).ShouldBe([_keptId]);
            flowExecutions.Select(x => x.Id).ShouldBe([_keptId]);
        }

        [Fact]
        public async Task A_deleted_executions_steps_are_not_read()
        {
            (await _tools.GetExecutionSteps(_deletedId)).ShouldBeEmpty();
            (await _tools.GetExecutionSteps(_keptId)).Count.ShouldBe(1);
        }

        [Fact]
        public async Task The_outcomes_do_not_count_a_deleted_execution()
        {
            IReadOnlyList<DbQueryTools.ExecutionOutcomeCount> outcomes = await _tools.CountExecutionOutcomes(0);

            outcomes.ShouldBe([new DbQueryTools.ExecutionOutcomeCount(ExecutionStatusEnum.COMPLETED.ToString(), 1)]);
        }
    }
}
