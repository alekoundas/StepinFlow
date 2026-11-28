using Business.Cleanup;
using Business.Cleanup.Cleaners;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Ports;
using DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using static Business.Tests.TestToken;

namespace Business.Tests.Cleanup
{
    /// <summary>
    /// What the cleanup on Home takes: the deleted executions' steps, screenshots and rows, the
    /// deleted flows' rows, and only those.
    /// </summary>
    public sealed class CleanupServiceTests : IDisposable
    {
        private const int MORE_THAN_A_CHUNK = 7_000;

        private readonly TestDatabase _database = new TestDatabase();
        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();

        // The history folder sits inside one of the test's own, so a name reaching outside it
        // reaches nothing else.
        private readonly string _sandbox = Path.Combine(Path.GetTempPath(), "stepinflow-cleanup-" + Guid.NewGuid().ToString("N")[..8]);
        private readonly string _historyFolder;

        public CleanupServiceTests()
        {
            _historyFolder = Path.Combine(_sandbox, "Execution History");
            Directory.CreateDirectory(_historyFolder);
        }

        public void Dispose()
        {
            _database.Dispose();

            if (Directory.Exists(_sandbox))
                Directory.Delete(_sandbox, recursive: true);
        }

        private CleanupService Cleanup(IIpcBroadcastService? broadcast = null, IDbContextFactory<AppDbContext>? database = null)
        {
            IDbContextFactory<AppDbContext> db = database ?? _database;

            return new CleanupService(
                db,
                new ExecutionCleaner(db, NullLogger<ExecutionCleaner>.Instance, _historyFolder),
                new FlowCleaner(db),
                new DatabaseFileCleaner(db, NullLogger<DatabaseFileCleaner>.Instance),
                broadcast ?? _broadcast,
                TimeProvider.System,
                NullLogger<CleanupService>.Instance);
        }

        private int SeedFlow(string name, bool isDeleted = false)
        {
            using AppDbContext db = _database.CreateDbContext();

            Flow flow = new Flow { Name = name, PublicId = Guid.NewGuid(), IsDeleted = isDeleted, IsHidden = isDeleted };
            db.Flows.Add(flow);
            db.SaveChanges();

            return flow.Id;
        }

        private int SeedStep(int flowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            FlowStep step = new FlowStep { FlowId = flowId, RootId = flowId, Name = "Find the button" };
            db.FlowSteps.Add(step);
            db.SaveChanges();

            return step.Id;
        }

        // Its screenshot on disk, in a folder of its own.
        private int SeedExecution(int flowId, string folderName, bool isDeleted, int steps = 3, int? flowStepId = null)
        {
            using AppDbContext db = _database.CreateDbContext();

            Execution execution = new Execution { FlowId = flowId, Status = ExecutionStatusEnum.STOPPED, ScreenshotFolderName = folderName, IsDeleted = isDeleted };
            db.Executions.Add(execution);
            db.SaveChanges();

            db.ExecutionSteps.AddRange(Enumerable.Range(0, steps).Select(i => new ExecutionStep { ExecutionId = execution.Id, Sequence = i, Name = "Find the button", FlowStepId = flowStepId }));
            db.SaveChanges();

            string folder = Path.Combine(_historyFolder, folderName);
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "0 Find the button.jpg"), [1, 2, 3]);

            return execution.Id;
        }

        private List<int> AllExecutionIds()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.Executions.OrderBy(x => x.Id).Select(x => x.Id).ToList();
        }

        private List<int> AllStepExecutionIds()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.ExecutionSteps.Select(x => x.ExecutionId).Distinct().Order().ToList();
        }

        private static async Task CleanUpAsync(CleanupService cleanup)
        {
            cleanup.Start().ShouldBeTrue();
            await cleanup.Completion;
        }


        [Fact]
        public async Task Cleaning_up_takes_the_deleted_executions_steps_screenshots_and_rows()
        {
            int flowId = SeedFlow("Firestone");
            SeedExecution(flowId, "Firestone - 1", isDeleted: true, steps: MORE_THAN_A_CHUNK);
            int kept = SeedExecution(flowId, "Firestone - 2", isDeleted: false);

            await CleanUpAsync(Cleanup());

            AllExecutionIds().ShouldBe([kept]);
            AllStepExecutionIds().ShouldBe([kept]);
            Directory.Exists(Path.Combine(_historyFolder, "Firestone - 1")).ShouldBeFalse();
            Directory.Exists(Path.Combine(_historyFolder, "Firestone - 2")).ShouldBeTrue();
        }

        // A sub-flow's steps were executed by its callers' executions too, which stay.
        [Fact]
        public async Task Cleaning_up_takes_the_deleted_flows_and_clears_the_links_to_their_steps()
        {
            int subFlowId = SeedFlow("Claim rewards", isDeleted: true);
            int subFlowStepId = SeedStep(subFlowId);
            int callerId = SeedFlow("Firestone");
            int callerExecutionId = SeedExecution(callerId, "Firestone - 1", isDeleted: false, flowStepId: subFlowStepId);

            await CleanUpAsync(Cleanup());

            using AppDbContext db = _database.CreateDbContext();
            db.Flows.Select(x => x.Id).ToList().ShouldBe([callerId]);
            db.FlowSteps.Any(x => x.RootId == subFlowId).ShouldBeFalse();
            db.ExecutionSteps.Where(x => x.ExecutionId == callerExecutionId).Select(x => x.FlowStepId).Distinct().ToList().ShouldBe([null]);
        }

        // The name comes from the database: one that reaches outside, or is the history itself, is left alone.
        // Windows drops a path's trailing dots and spaces, so "...", " " and ".. " are the history itself too.
        [Theory]
        [InlineData("..")]
        [InlineData(".")]
        [InlineData("...")]
        [InlineData(" ")]
        [InlineData(".. ")]
        [InlineData(@"..\Database")]
        public async Task A_folder_name_that_is_not_one_of_the_historys_own_is_not_deleted(string folderName)
        {
            int flowId = SeedFlow("Firestone");
            int executionId = SeedExecution(flowId, "Firestone - 1", isDeleted: true);
            using (AppDbContext db = _database.CreateDbContext())
            {
                db.Executions.Where(x => x.Id == executionId).ExecuteUpdate(x => x.SetProperty(execution => execution.ScreenshotFolderName, folderName));
            }

            await CleanUpAsync(Cleanup());

            AllExecutionIds().ShouldBeEmpty();
            Directory.Exists(Path.Combine(_historyFolder, "Firestone - 1")).ShouldBeTrue();
        }

        [Fact]
        public async Task The_status_says_what_the_deletes_left()
        {
            int flowId = SeedFlow("Firestone");
            SeedExecution(flowId, "Firestone - 1", isDeleted: true);
            SeedExecution(flowId, "Firestone - 2", isDeleted: true);
            SeedExecution(flowId, "Firestone - 3", isDeleted: false);
            SeedFlow("Claim rewards", isDeleted: true);

            CleanupStatusDto status = await Cleanup().GetStatusAsync(Ct);

            (status.ExecutionCount, status.FlowCount).ShouldBe((2, 1));
            status.Bytes.ShouldBeGreaterThan(0);
            status.IsWorthCleaning.ShouldBeFalse();
            status.Progress.ShouldBeNull();
        }

        [Fact]
        public async Task Enough_to_win_back_is_worth_the_card_on_Home()
        {
            SeedExecution(SeedFlow("Firestone"), "Firestone - 1", isDeleted: true);
            using (FileStream screenshot = File.Create(Path.Combine(_historyFolder, "Firestone - 1", "1 Big.jpg")))
                screenshot.SetLength(60L * 1024 * 1024);

            CleanupStatusDto status = await Cleanup().GetStatusAsync(Ct);

            status.IsWorthCleaning.ShouldBeTrue();
        }

        [Fact]
        public async Task It_says_how_it_goes_and_ends_done()
        {
            SeedExecution(SeedFlow("Firestone"), "Firestone - 1", isDeleted: true, steps: MORE_THAN_A_CHUNK);

            await CleanUpAsync(Cleanup());

            List<CleanupProgressDto> sent = _broadcast.Sent.Where(x => x.Type == BroadcastTypeEnum.CLEANUP_PROGRESS).Select(x => (CleanupProgressDto)x.Payload!).ToList();
            sent.Select(x => x.Stage).Distinct().ShouldBe([CleanupStageEnum.EXECUTIONS, CleanupStageEnum.FLOWS, CleanupStageEnum.SPACE]);
            sent.ShouldContain(x => x.Stage == CleanupStageEnum.EXECUTIONS && x.Done == MORE_THAN_A_CHUNK && x.Total == MORE_THAN_A_CHUNK);

            CleanupProgressDto last = sent[^1];
            (last.IsDone, last.Error).ShouldBe((true, string.Empty));
        }

        [Fact]
        public async Task Only_one_cleanup_goes_at_a_time()
        {
            HeldBroadcast held = new HeldBroadcast();
            CleanupService cleanup = Cleanup(held);

            cleanup.Start().ShouldBeTrue();
            await held.Reached;

            cleanup.Start().ShouldBeFalse();
            (await cleanup.GetStatusAsync(Ct)).Progress.ShouldNotBeNull();

            held.Release();
            await cleanup.Completion;

            cleanup.Start().ShouldBeTrue();
            await cleanup.Completion;
        }

        // What is left waits for the next cleanup.
        [Fact]
        public async Task Closing_the_app_stops_it_between_two_chunks()
        {
            int executionId = SeedExecution(SeedFlow("Firestone"), "Firestone - 1", isDeleted: true);
            HeldBroadcast held = new HeldBroadcast();
            CleanupService cleanup = Cleanup(held);

            cleanup.Start().ShouldBeTrue();
            await held.Reached;

            ValueTask closing = cleanup.DisposeAsync();
            held.Release();
            await closing;

            AllExecutionIds().ShouldBe([executionId]);
            cleanup.Start().ShouldBeFalse();
        }

        // A file, since that is where the space is.
        [Fact]
        public async Task Cleaning_up_hands_the_space_back_to_the_disk()
        {
            string file = Path.Combine(_sandbox, "cleanup.db");
            FileDatabase database = new FileDatabase(file);

            await using (AppDbContext db = database.CreateDbContext())
            {
                Flow flow = new Flow { Name = "Firestone", PublicId = Guid.NewGuid() };
                db.Flows.Add(flow);
                await db.SaveChangesAsync(Ct);

                Execution execution = new Execution { FlowId = flow.Id, IsDeleted = true };
                db.Executions.Add(execution);
                await db.SaveChangesAsync(Ct);

                db.ExecutionSteps.AddRange(Enumerable.Range(0, 10_000).Select(i => new ExecutionStep { ExecutionId = execution.Id, Sequence = i, Message = new string('x', 200) }));
                await db.SaveChangesAsync(Ct);
                await AppDbContextInitialize.EmptyWALAsync(db, Ct);
            }

            long full = new FileInfo(file).Length;

            await CleanUpAsync(Cleanup(database: database));

            await using (AppDbContext db = database.CreateDbContext())
                (await AppDbContextInitialize.FreePageCountAsync(db, Ct)).ShouldBe(0);

            SqliteConnection.ClearAllPools();
            new FileInfo(file).Length.ShouldBeLessThan(full / 4);
        }


        // ================================================================
        // Private types
        // ================================================================

        // Holds the cleanup at its first word, so a test can act while it is going.
        private sealed class HeldBroadcast : IIpcBroadcastService
        {
            private readonly TaskCompletionSource _reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource _released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            public Task Reached
            {
                get { return _reached.Task; }
            }

            public void Release()
            {
                _released.TrySetResult();
            }

            public async ValueTask SendAsync<T>(BroadcastTypeEnum type, T payload)
            {
                _reached.TrySetResult();
                await _released.Task;
            }
        }

        private sealed class FileDatabase : IDbContextFactory<AppDbContext>
        {
            private readonly DbContextOptions<AppDbContext> _options;

            public FileDatabase(string file)
            {
                _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={file};Pooling=False").Options;

                using AppDbContext db = CreateDbContext();
                db.Database.Migrate();
                AppDbContextInitialize.SetWALMode(db);
                AppDbContextInitialize.SetVacuumMode(db);
            }

            public AppDbContext CreateDbContext()
            {
                return new AppDbContext(_options);
            }
        }
    }
}
