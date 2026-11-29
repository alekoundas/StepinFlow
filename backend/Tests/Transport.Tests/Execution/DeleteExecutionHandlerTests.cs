using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Transport.Ipc.Handlers;
using Transport.Tests.Fakes;

namespace Transport.Tests.Execution
{
    /// <summary>Deleting one execution, unless it is the one going now.</summary>
    public sealed class DeleteExecutionHandlerTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly FakeExecutionEngine _engine = new FakeExecutionEngine();

        public void Dispose()
        {
            _database.Dispose();
        }

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        private Task<ResultDto<bool>> DeleteAsync(int executionId)
        {
            return new DeleteExecutionHandler(TestDataService.For(_database), _engine).HandleAsync(executionId, Ct);
        }

        private int SeedExecution()
        {
            using AppDbContext db = _database.CreateDbContext();

            Flow flow = new Flow { Name = "Firestone", PublicId = Guid.NewGuid() };
            db.Flows.Add(flow);
            db.SaveChanges();

            Core.Models.Database.Execution execution = new Core.Models.Database.Execution { FlowId = flow.Id, Status = ExecutionStatusEnum.RUNNING };
            db.Executions.Add(execution);
            db.SaveChanges();

            return execution.Id;
        }

        private bool IsListed(int executionId)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.Executions.Any(x => x.Id == executionId && !x.IsDeleted);
        }

        [Fact]
        public async Task The_execution_going_now_is_not_deleted()
        {
            int executionId = SeedExecution();
            _engine.IsExecuting = true;
            _engine.ExecutionId = executionId;

            ResultDto<bool> result = await DeleteAsync(executionId);

            result.IsSuccess.ShouldBeFalse();
            IsListed(executionId).ShouldBeTrue();
        }

        [Fact]
        public async Task An_execution_is_deleted_while_another_one_goes()
        {
            int executionId = SeedExecution();
            _engine.IsExecuting = true;
            _engine.ExecutionId = executionId + 1;

            ResultDto<bool> result = await DeleteAsync(executionId);

            result.IsSuccess.ShouldBeTrue();
            IsListed(executionId).ShouldBeFalse();
        }
    }
}
