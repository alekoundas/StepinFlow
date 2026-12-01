using Business.Flows.DataService;
using Business.Repository;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;
using DataAccess;
using static Business.Tests.TestToken;

namespace Business.Tests.Flows
{
    /// <summary>
    /// Deleting executions, one or a flow's, and a flow with its executions: gone from every query
    /// at once, their rows left for the cleanup on Home. The one executing now is the handlers' to keep.
    /// </summary>
    public sealed class ExecutionDataServiceTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly FlowChangeQueue _changes = new FlowChangeQueue();
        private readonly DataService _data;

        public ExecutionDataServiceTests()
        {
            _data = TestDataService.For(_database, _changes);
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private int SeedFlow(string name, bool isSubFlow = false)
        {
            using AppDbContext db = _database.CreateDbContext();

            Flow flow = new Flow { Name = name, PublicId = Guid.NewGuid(), IsSubFlow = isSubFlow };
            db.Flows.Add(flow);
            db.SaveChanges();

            return flow.Id;
        }

        private int SeedExecution(int flowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            Execution execution = new Execution { FlowId = flowId, Status = ExecutionStatusEnum.STOPPED };
            db.Executions.Add(execution);
            db.SaveChanges();

            for (int i = 0; i < 3; i++)
                db.ExecutionSteps.Add(new ExecutionStep { ExecutionId = execution.Id, Sequence = i, Name = "Find the button" });
            db.SaveChanges();

            return execution.Id;
        }

        private int SeedSubFlowCall(int callerId, int subFlowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            FlowStep step = new FlowStep { FlowId = callerId, RootId = callerId, Name = "Claim", FlowStepType = FlowStepTypeEnum.SUB_FLOW, SubFlowId = subFlowId };
            db.FlowSteps.Add(step);
            db.SaveChanges();

            return step.Id;
        }

        // What every page sees.
        private List<int> ExecutionIds()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.Executions.Where(x => !x.IsDeleted).OrderBy(x => x.Id).Select(x => x.Id).ToList();
        }

        private List<int> StepExecutionIds()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.ExecutionSteps.Where(x => !x.Execution.IsDeleted).Select(x => x.ExecutionId).Distinct().Order().ToList();
        }

        // What the cleanup will find.
        private List<int> DeletedExecutionIds()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.Executions.Where(x => x.IsDeleted).OrderBy(x => x.Id).Select(x => x.Id).ToList();
        }

        // What the repository will write again.
        private List<int> ChangedFlowIds()
        {
            List<int> flowIds = [];
            while (_changes.Reader.TryRead(out int flowId))
                flowIds.Add(flowId);

            return flowIds;
        }


        [Fact]
        public async Task Deleting_an_execution_hides_it_at_once_and_leaves_its_rows_for_the_cleanup()
        {
            int flowId = SeedFlow("Firestone");
            int deleted = SeedExecution(flowId);
            int kept = SeedExecution(flowId);

            ResultDto<bool> result = await _data.Execution.DeleteAsync(deleted, Ct);

            result.IsSuccess.ShouldBeTrue();
            ExecutionIds().ShouldBe([kept]);
            StepExecutionIds().ShouldBe([kept]);
            DeletedExecutionIds().ShouldBe([deleted]);

            using AppDbContext db = _database.CreateDbContext();
            db.ExecutionSteps.Count(x => x.ExecutionId == deleted).ShouldBe(3);
        }

        [Fact]
        public async Task Deleting_an_execution_twice_says_it_is_not_there_any_more()
        {
            int executionId = SeedExecution(SeedFlow("Firestone"));
            await _data.Execution.DeleteAsync(executionId, Ct);

            ResultDto<bool> again = await _data.Execution.DeleteAsync(executionId, Ct);

            again.IsSuccess.ShouldBeFalse();
        }

        [Fact]
        public async Task Deleting_a_flows_executions_leaves_the_one_it_is_told_to_and_other_flows()
        {
            int flowId = SeedFlow("Firestone");
            int deleted = SeedExecution(flowId);
            int kept = SeedExecution(flowId);
            int other = SeedExecution(SeedFlow("Login"));

            ResultDto<int> result = await _data.Execution.DeleteForFlowAsync(flowId, kept, Ct);

            result.Data.ShouldBe(1);
            ExecutionIds().ShouldBe([kept, other]);
            DeletedExecutionIds().ShouldBe([deleted]);
        }

        // One deleted before is not deleted again, so it is not counted again either.
        [Fact]
        public async Task Deleting_a_flows_executions_counts_only_the_ones_it_deleted()
        {
            int flowId = SeedFlow("Firestone");
            int first = SeedExecution(flowId);
            await _data.Execution.DeleteAsync(first, Ct);
            SeedExecution(flowId);

            ResultDto<int> result = await _data.Execution.DeleteForFlowAsync(flowId, 0, Ct);

            result.Data.ShouldBe(1);
        }

        // An import over a flow says how many executions it has, as the Executions page counts them.
        [Fact]
        public async Task An_import_counts_only_the_executions_not_deleted()
        {
            int flowId = SeedFlow("Firestone");
            int deleted = SeedExecution(flowId);
            SeedExecution(flowId);
            await _data.Execution.DeleteAsync(deleted, Ct);

            Guid publicId;
            using (AppDbContext db = _database.CreateDbContext())
                publicId = db.Flows.Single(x => x.Id == flowId).PublicId;

            FlowScriptImportTargetDto target = await _data.Flow.GetImportTargetAsync(publicId, "Firestone", Ct);

            target.ExecutionCount.ShouldBe(1);
        }

        [Fact]
        public async Task Deleting_a_flows_executions_with_none_to_keep_takes_them_all()
        {
            int flowId = SeedFlow("Firestone");
            int first = SeedExecution(flowId);
            int second = SeedExecution(flowId);

            ResultDto<int> result = await _data.Execution.DeleteForFlowAsync(flowId, 0, Ct);

            result.Data.ShouldBe(2);
            DeletedExecutionIds().ShouldBe([first, second]);
        }

        [Fact]
        public async Task Deleting_a_flow_hides_it_and_its_executions_for_good()
        {
            int flowId = SeedFlow("Firestone");
            int executionId = SeedExecution(flowId);

            ResultDto<bool> result = await _data.Flow.DeleteAsync(flowId, Ct);

            result.IsSuccess.ShouldBeTrue();
            ExecutionIds().ShouldBeEmpty();
            DeletedExecutionIds().ShouldBe([executionId]);
            ChangedFlowIds().ShouldContain(flowId);

            using AppDbContext db = _database.CreateDbContext();
            Flow flow = db.Flows.Single(x => x.Id == flowId);
            (flow.IsDeleted, flow.IsHidden).ShouldBe((true, true));
        }

        // As deleting the row would: the validator then says the step has no sub-flow.
        [Fact]
        public async Task Deleting_a_sub_flow_clears_its_callers_and_has_their_scripts_written_again()
        {
            int subFlowId = SeedFlow("Claim rewards", isSubFlow: true);
            int callerId = SeedFlow("Firestone");
            int stepId = SeedSubFlowCall(callerId, subFlowId);

            await _data.Flow.DeleteAsync(subFlowId, Ct);

            using AppDbContext db = _database.CreateDbContext();
            db.FlowSteps.Single(x => x.Id == stepId).SubFlowId.ShouldBeNull();
            ChangedFlowIds().ShouldContain(callerId);
        }

        [Fact]
        public async Task A_deleted_flows_name_is_free_at_once()
        {
            int flowId = SeedFlow("Firestone");
            await _data.Flow.DeleteAsync(flowId, Ct);

            ResultDto<int> created = await _data.Flow.CreateAsync(new Flow { Name = "Firestone" }, Ct);

            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);
        }

        // A branch that still has the flow, or its script imported again, brings it back as a new
        // one: the deleted row keeps its Id until the cleanup, and only the live flows share none.
        [Fact]
        public async Task A_deleted_flows_script_comes_back_as_a_new_flow()
        {
            int flowId = SeedFlow("Firestone");
            Guid publicId;
            using (AppDbContext db = _database.CreateDbContext())
                publicId = db.Flows.Single(x => x.Id == flowId).PublicId;

            await _data.Flow.DeleteAsync(flowId, Ct);

            FlowScriptImportTargetDto target = await _data.Flow.GetImportTargetAsync(publicId, "Firestone", Ct);
            target.FlowId.ShouldBeNull();
            target.NameTaken.ShouldBeNull();

            using (AppDbContext db = _database.CreateDbContext())
            {
                db.Flows.Add(new Flow { Name = "Firestone", PublicId = publicId });
                db.SaveChanges();

                db.Flows.Count(x => x.PublicId == publicId).ShouldBe(2);
            }
        }
    }
}
