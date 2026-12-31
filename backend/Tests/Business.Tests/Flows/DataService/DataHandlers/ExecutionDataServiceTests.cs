using Business.Flows.DataService.DataHandlers;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore.Storage;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace Business.Tests.Flows
{
    /// <summary>
    /// Deleting executions, one or a flow's: gone from every query at once, their rows left for the
    /// cleanup on Home. The one executing now is the handlers' to keep.
    /// </summary>
    public sealed class ExecutionDataServiceTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly ExecutionDataService _executions;

        public ExecutionDataServiceTests()
        {
            _executions = TestDataService.For(_database).Execution;
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private int SeedExecution(int flowId)
        {
            return _database.SaveExecution(
                new Execution { FlowId = flowId, Status = ExecutionStatusEnum.STOPPED },
                new ExecutionStep { Name = "Find the button" },
                new ExecutionStep { Name = "Click it" },
                new ExecutionStep { Name = "Wait" });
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


        [Fact]
        public async Task Deleting_an_execution_hides_it_at_once_and_leaves_its_rows_for_the_cleanup()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Firestone" });
            int deleted = SeedExecution(flowId);
            int kept = SeedExecution(flowId);

            ResultDto<bool> result = await _executions.DeleteAsync(deleted, Ct);

            (result.IsSuccess, result.Data).ShouldBe((true, true));
            ExecutionIds().ShouldBe([kept]);
            StepExecutionIds().ShouldBe([kept]);
            DeletedExecutionIds().ShouldBe([deleted]);

            using AppDbContext db = _database.CreateDbContext();
            db.ExecutionSteps.Count(x => x.ExecutionId == deleted).ShouldBe(3);
        }

        [Fact]
        public async Task An_execution_that_is_not_there_any_more_is_refused()
        {
            int executionId = SeedExecution(_database.SaveFlow(new Flow { Name = "Firestone" }));
            await _executions.DeleteAsync(executionId, Ct);

            ResultDto<bool> again = await _executions.DeleteAsync(executionId, Ct);
            ResultDto<bool> neverThere = await _executions.DeleteAsync(99, Ct);

            (again.IsSuccess, again.ErrorMessage).ShouldBe((false, "That execution is not there any more."));
            (neverThere.IsSuccess, neverThere.ErrorMessage).ShouldBe((false, "That execution is not there any more."));
        }

        [Fact]
        public async Task Deleting_a_flows_executions_leaves_the_one_it_is_told_to_and_other_flows()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Firestone" });
            int deleted = SeedExecution(flowId);
            int kept = SeedExecution(flowId);
            int other = SeedExecution(_database.SaveFlow(new Flow { Name = "Login" }));

            ResultDto<int> result = await _executions.DeleteForFlowAsync(flowId, kept, Ct);

            (result.IsSuccess, result.Data).ShouldBe((true, 1));
            ExecutionIds().ShouldBe([kept, other]);
            DeletedExecutionIds().ShouldBe([deleted]);
        }

        // One deleted before is not deleted again, so it is not counted again either.
        [Fact]
        public async Task Deleting_a_flows_executions_counts_only_the_ones_it_deleted()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Firestone" });
            int first = SeedExecution(flowId);
            await _executions.DeleteAsync(first, Ct);
            SeedExecution(flowId);

            (await _executions.DeleteForFlowAsync(flowId, 0, Ct)).Data.ShouldBe(1);
            ResultDto<int> none = await _executions.DeleteForFlowAsync(flowId, 0, Ct);

            (none.IsSuccess, none.Data).ShouldBe((true, 0));
        }

        [Fact]
        public async Task Deleting_a_flows_executions_with_none_to_keep_takes_them_all()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Firestone" });
            int first = SeedExecution(flowId);
            int second = SeedExecution(flowId);

            ResultDto<int> result = await _executions.DeleteForFlowAsync(flowId, 0, Ct);

            result.Data.ShouldBe(2);
            DeletedExecutionIds().ShouldBe([first, second]);
        }

        [Fact]
        public async Task Deleting_inside_a_transaction_ends_with_it()
        {
            int executionId = SeedExecution(_database.SaveFlow(new Flow { Name = "Firestone" }));

            await using (AppDbContext db = _database.CreateDbContext())
            {
                await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(Ct);
                (await ExecutionDataService.DeleteWhereAsync(db, x => x.Id == executionId, Ct)).ShouldBe(1);
                await transaction.RollbackAsync(Ct);
            }

            ExecutionIds().ShouldBe([executionId]);
        }

        [Fact]
        public async Task A_cancelled_delete_leaves_every_execution()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Firestone" });
            int executionId = SeedExecution(flowId);
            CancellationToken cancelled = new CancellationToken(canceled: true);

            await Should.ThrowAsync<OperationCanceledException>(() => _executions.DeleteAsync(executionId, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _executions.DeleteForFlowAsync(flowId, 0, cancelled));

            ExecutionIds().ShouldBe([executionId]);
        }
    }
}
