using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Transport.Ipc.Handlers;
using Transport.Tests.Fakes;

namespace Transport.Tests.Flows
{
    /// <summary>Deleting a flow, unless an execution is using it, as its own or as a sub-flow it calls.</summary>
    public sealed class DeleteFlowHandlerTests : IDisposable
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

        private Task<ResultDto<bool>> DeleteAsync(int flowId)
        {
            return new DeleteFlowHandler(TestDataService.For(_database), _engine).HandleAsync(flowId, Ct);
        }

        private int SeedFlow()
        {
            using AppDbContext db = _database.CreateDbContext();

            Flow flow = new Flow { Name = "Claim rewards", PublicId = Guid.NewGuid(), IsSubFlow = true };
            db.Flows.Add(flow);
            db.SaveChanges();

            return flow.Id;
        }

        private bool IsDeleted(int flowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.Flows.Single(x => x.Id == flowId).IsDeleted;
        }

        [Fact]
        public async Task A_flow_an_execution_is_using_is_not_deleted()
        {
            int flowId = SeedFlow();
            _engine.IsExecuting = true;
            _engine.ExecutingFlowIds.Add(flowId);

            ResultDto<bool> result = await DeleteAsync(flowId);

            result.IsSuccess.ShouldBeFalse();
            IsDeleted(flowId).ShouldBeFalse();
        }

        [Fact]
        public async Task A_flow_no_execution_is_using_is_deleted()
        {
            int flowId = SeedFlow();
            _engine.IsExecuting = true;
            _engine.ExecutingFlowIds.Add(flowId + 1);

            ResultDto<bool> result = await DeleteAsync(flowId);

            result.IsSuccess.ShouldBeTrue();
            IsDeleted(flowId).ShouldBeTrue();
        }
    }
}
