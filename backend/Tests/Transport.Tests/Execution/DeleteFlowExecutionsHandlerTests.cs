using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Transport.Ipc.Handlers;
using Transport.Tests.Fakes;

namespace Transport.Tests.Execution
{
    /// <summary>Deleting every execution of a flow, but the one going now.</summary>
    public sealed class DeleteFlowExecutionsHandlerTests : IDisposable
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

        private Task<ResultDto<int>> DeleteAsync(int flowId)
        {
            return new DeleteFlowExecutionsHandler(TestDataService.For(_database), _engine).HandleAsync(flowId, Ct);
        }

        private int SeedFlow()
        {
            using AppDbContext db = _database.CreateDbContext();

            Flow flow = new Flow { Name = "Firestone", PublicId = Guid.NewGuid() };
            db.Flows.Add(flow);
            db.SaveChanges();

            return flow.Id;
        }

        private int SeedExecution(int flowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            Core.Models.Database.Execution execution = new Core.Models.Database.Execution { FlowId = flowId, Status = ExecutionStatusEnum.STOPPED };
            db.Executions.Add(execution);
            db.SaveChanges();

            return execution.Id;
        }

        private List<int> ListedIds()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.Executions.Where(x => !x.IsDeleted).OrderBy(x => x.Id).Select(x => x.Id).ToList();
        }

        [Fact]
        public async Task The_execution_going_now_is_left_and_the_rest_go()
        {
            int flowId = SeedFlow();
            SeedExecution(flowId);
            int going = SeedExecution(flowId);
            _engine.IsExecuting = true;
            _engine.ExecutionId = going;

            ResultDto<int> result = await DeleteAsync(flowId);

            result.Data.ShouldBe(1);
            ListedIds().ShouldBe([going]);
        }

        // The engine still names the last execution it went through, and with nothing going that one goes too.
        [Fact]
        public async Task With_nothing_going_every_execution_of_the_flow_goes()
        {
            int flowId = SeedFlow();
            _engine.ExecutionId = SeedExecution(flowId);
            SeedExecution(flowId);

            ResultDto<int> result = await DeleteAsync(flowId);

            result.Data.ShouldBe(2);
            ListedIds().ShouldBeEmpty();
        }
    }
}
