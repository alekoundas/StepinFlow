using Business.Ai.Tools;
using Core.Enums;
using Core.Models.Database;
using Tests.Shared;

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

            _flowId = _database.SaveFlow(new Flow { Name = "Firestone" });
            _keptId = _database.SaveExecution(
                new Execution { FlowId = _flowId, Status = ExecutionStatusEnum.COMPLETED },
                new ExecutionStep { Name = "Claim", FlowStepType = FlowStepTypeEnum.WAIT });
            _deletedId = _database.SaveExecution(
                new Execution { FlowId = _flowId, Status = ExecutionStatusEnum.FAILED, IsDeleted = true },
                new ExecutionStep { Name = "Claim", FlowStepType = FlowStepTypeEnum.WAIT });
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

        // As many as GetFlowSteps lists.
        [Fact]
        public async Task A_flows_steps_are_counted_however_deep_they_are()
        {
            FlowStep find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            FlowStep found = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = find };
            FlowStep notFound = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, Name = "Failure", ParentFlowStep = find };
            FlowStep click = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, Name = "Click", ParentFlowStep = found };
            int flowId = _database.SaveFlow(new Flow { Name = "Claim rewards" }, find, found, notFound, click);

            (await _tools.SearchFlows("")).Select(x => (x.Name, x.StepCount)).ShouldBe([("Claim rewards", 2), ("Firestone", 0)]);
            (await _tools.GetFlow(flowId))?.StepCount.ShouldBe(2);
            (await _tools.GetFlowSteps(flowId, "")).Count.ShouldBe(2);
        }
    }
}
