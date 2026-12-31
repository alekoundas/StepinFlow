using Business.Cleanup;
using Business.Cleanup.Cleaners;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Tests.Shared;
using Tests.Shared.Fakes;
using static Business.Tests.Flows.FlowTree;
using static Tests.Shared.TestToken;

namespace Business.Tests.Cleanup.Cleaners
{
    /// <summary>The deleted flows' rows, and nothing of the others.</summary>
    public sealed class FlowCleanerTests : IDisposable
    {
        private const int CHUNK = 5_000;

        private readonly WrittenRows _written = new WrittenRows();
        private readonly TestDatabase _database;
        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();
        private readonly CleanupProgress _progress;
        private readonly FlowCleaner _cleaner;

        public FlowCleanerTests()
        {
            _database = new TestDatabase(null, _written);
            _progress = new CleanupProgress(_broadcast, new HurryingClock());
            _cleaner = new FlowCleaner(_database);
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        // A flow of each kind that is linked to others, so nothing left would go unseen. A hidden one
        // belongs to another branch, and comes back with it.
        private int SaveFlow(string name, bool isDeleted, bool isHidden)
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowArea header = new FlowArea { Name = "Header", ParentFlowArea = browser };
            FlowPoint menu = new FlowPoint { Name = "Menu", FlowArea = header };
            FlowTemplate button = new FlowTemplate { Name = "template-a1b2c.png", TemplateImage = [1] };
            FlowStep[] find = Search("Find");
            (find[0].FlowArea, find[0].FlowStepTemplates) = (header, [new FlowStepTemplate { FlowTemplate = button }]);
            FlowStep drag = Step(FlowStepTypeEnum.CURSOR_DRAG, "Drag", find[1]);
            (drag.FlowStepReference, drag.FlowPointEnd) = (find[0], menu);
            Flow flow = new Flow { Name = name, IsDeleted = isDeleted, IsHidden = isHidden, FlowAreas = [browser, header], FlowPoints = [menu], FlowInputs = [new FlowInput { Name = "email" }], FlowTemplates = [button] };

            return _database.SaveFlow(flow, [.. find, drag]);
        }

        [Fact]
        public async Task The_deleted_flows_go_with_everything_they_have()
        {
            SaveFlow("Shop", isDeleted: false, isHidden: false);
            SaveFlow("Another branch's", isDeleted: false, isHidden: true);
            List<string> before = _database.EveryRow();
            SaveFlow("Checkout", isDeleted: true, isHidden: true);
            SaveFlow("Returns", isDeleted: true, isHidden: true);

            await _cleaner.CleanAsync(_progress, Ct);

            _database.EveryRow().ShouldBe(before);
            _broadcast.Sent.Select(x => (CleanupProgressDto)x.Payload!).Select(x => (x.Stage, x.Done, x.Total)).ShouldBe([(CleanupStageEnum.FLOWS, 0, 2), (CleanupStageEnum.FLOWS, 1, 2), (CleanupStageEnum.FLOWS, 2, 2)]);
        }

        // Its callers executed a sub-flow's steps too, and their history stays.
        [Fact]
        public async Task An_execution_keeps_the_steps_it_executed_of_a_deleted_flow()
        {
            FlowStep pay = Loop("Pay");
            _database.SaveFlow(new Flow { Name = "Checkout", IsDeleted = true, IsHidden = true }, pay);
            FlowStep retry = Loop("Retry");
            int shop = _database.SaveFlow(new Flow { Name = "Shop" }, retry);
            int executionId = _database.SaveExecution(
                new Execution { FlowId = shop },
                new ExecutionStep { Name = "Pay", FlowStepId = pay.Id },
                new ExecutionStep { Name = "Retry", FlowStepId = retry.Id },
                new ExecutionStep { Name = "Long gone" });

            await _cleaner.CleanAsync(_progress, Ct);

            using AppDbContext db = _database.CreateDbContext();
            db.ExecutionSteps.Where(x => x.ExecutionId == executionId).OrderBy(x => x.Sequence).ToList().Select(x => (x.Name, x.FlowStepId)).ShouldBe([("Pay", null), ("Retry", retry.Id), ("Long gone", null)]);
        }

        // Deleting the step would let go of them all in one write, for weeks of executions millions.
        [Theory]
        [InlineData(CHUNK, 0)]
        [InlineData(CHUNK + 1, 1)]
        public async Task No_write_takes_more_than_a_chunk_of_links(int links, int second)
        {
            FlowStep pay = Loop("Pay");
            _database.SaveFlow(new Flow { Name = "Checkout", IsDeleted = true, IsHidden = true }, pay);
            int shop = _database.SaveFlow(new Flow { Name = "Shop" });
            _database.SaveExecution(new Execution { FlowId = shop }, Enumerable.Range(0, links).Select(x => new ExecutionStep { FlowStepId = pay.Id }).ToArray());

            await _cleaner.CleanAsync(_progress, Ct);

            _written.Writes.ShouldBe([$"UPDATE ExecutionSteps {CHUNK}", $"UPDATE ExecutionSteps {second}", "DELETE Flows 1"]);
        }

        [Fact]
        public async Task The_flows_left_when_it_was_stopped_go_with_the_next_cleanup()
        {
            List<string> before = _database.EveryRow();
            SaveFlow("Checkout", isDeleted: true, isHidden: true);
            int returns = SaveFlow("Returns", isDeleted: true, isHidden: true);
            using CancellationTokenSource closing = new CancellationTokenSource();
            _broadcast.HoldAt(x => x is CleanupProgressDto { Done: 1 });

            Task cleaning = _cleaner.CleanAsync(_progress, closing.Token);
            await _broadcast.SentAsync(x => x is CleanupProgressDto { Done: 1 });
            await closing.CancelAsync();
            _broadcast.Release();
            await Should.ThrowAsync<OperationCanceledException>(cleaning);

            using (AppDbContext db = _database.CreateDbContext())
                db.Flows.Select(x => x.Id).ToList().ShouldBe([returns]);

            await _cleaner.CleanAsync(_progress, Ct);

            _database.EveryRow().ShouldBe(before);
        }
    }
}
