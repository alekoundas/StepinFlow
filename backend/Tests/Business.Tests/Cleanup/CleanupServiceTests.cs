using Business.Cleanup;
using Business.Cleanup.Cleaners;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tests.Shared;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Cleanup
{
    /// <summary>
    /// The cleanup on Home: what it would take, its three stages in order, one at a time, and what
    /// it says when it ends.
    /// </summary>
    public sealed class CleanupServiceTests : IDisposable
    {
        private const long WORTH_THE_CARD = 50L * 1024 * 1024;

        private readonly TestDatabase _database = new TestDatabase();
        private readonly TestHistory _history;
        private readonly TestLog _log = new TestLog("Business");
        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();

        public CleanupServiceTests()
        {
            _history = new TestHistory(_database);
        }

        public void Dispose()
        {
            _history.Dispose();
            _database.Dispose();
        }

        private CleanupService CleanupOf(IDbContextFactory<AppDbContext> database)
        {
            LoggerFactory logs = new LoggerFactory([_log]);

            return new CleanupService(
                database,
                new ExecutionCleaner(database, _history.Paths, logs.CreateLogger<ExecutionCleaner>()),
                new FlowCleaner(database),
                new DatabaseFileCleaner(database, logs.CreateLogger<DatabaseFileCleaner>()),
                _broadcast,
                new HurryingClock(),
                logs.CreateLogger<CleanupService>());
        }

        private List<CleanupProgressDto> Told()
        {
            return _broadcast.Sent.Select(x => (CleanupProgressDto)x.Payload!).ToList();
        }

        // ================================================================
        // The status
        // ================================================================

        [Fact]
        public async Task With_nothing_deleted_there_is_nothing_to_win_back()
        {
            CleanupStatusDto nothingYet = await CleanupOf(_database).GetStatusAsync(Ct);
            _history.Save(_database.SaveFlow(new Flow { Name = "Shop", IsHidden = true }), "Shop - 1", isDeleted: false);
            CleanupStatusDto nothingDeleted = await CleanupOf(_database).GetStatusAsync(Ct);

            nothingYet.ShouldBeEquivalentTo(new CleanupStatusDto());
            nothingDeleted.ShouldBeEquivalentTo(new CleanupStatusDto());
        }

        // The screenshots of each are three bytes.
        [Theory]
        [InlineData(2, 4, 3)]
        [InlineData(1, 0, 0)]
        public async Task The_deleted_executions_are_worth_their_steps_share_of_the_database_and_their_screenshots(int first, int second, int kept)
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop" });
            _history.Save(shop, "Shop - 1", isDeleted: true, first);
            _history.Save(shop, "Shop - 2", isDeleted: true, second);
            _history.Save(shop, "Shop - 3", isDeleted: false, kept);
            _database.SaveFlow(new Flow { Name = "Checkout", IsDeleted = true, IsHidden = true });

            CleanupStatusDto status = await CleanupOf(_database).GetStatusAsync(Ct);

            await using AppDbContext db = _database.CreateDbContext();
            long used = await AppDbContextInitialize.PageCountAsync(db, Ct) * await AppDbContextInitialize.PageSizeAsync(db, Ct);
            status.ShouldBeEquivalentTo(new CleanupStatusDto { ExecutionCount = 2, FlowCount = 1, Bytes = (long)((double)used * (first + second) / (first + second + kept)) + 6 });
        }

        // Only where they can be given back: a database never switched to it keeps them for itself.
        // The deleted steps' share is of the rest.
        [Fact]
        public async Task The_free_pages_count_where_the_disk_can_have_them_back()
        {
            string file = Path.Combine(_history.Paths.GetAppDataPath(), "cleanup.db");
            using TestDatabase switched = TestDatabase.InFile(file);

            foreach (TestDatabase database in new[] { _database, switched })
            {
                int shop = database.SaveFlow(new Flow { Name = "Shop" });
                database.SaveExecution(new Execution { FlowId = shop, IsDeleted = true }, new ExecutionStep());
                database.SaveExecution(new Execution { FlowId = shop }, new ExecutionStep());
                int checkout = database.SaveFlow(new Flow { Name = "Checkout", FlowTemplates = [new FlowTemplate { TemplateImage = new byte[1_000_000] }] });

                await using AppDbContext db = database.CreateDbContext();
                await db.Flows.Where(x => x.Id == checkout).ExecuteDeleteAsync(Ct);
                long pageSize = await AppDbContextInitialize.PageSizeAsync(db, Ct);
                long used = await AppDbContextInitialize.PageCountAsync(db, Ct) * pageSize;
                long free = await AppDbContextInitialize.FreePageCountAsync(db, Ct) * pageSize;
                free.ShouldBeGreaterThan(900_000);

                long bytes = used / 2;
                if (database == switched)
                    bytes = free + ((used - free) / 2);

                (await CleanupOf(database).GetStatusAsync(Ct)).Bytes.ShouldBe(bytes);
            }
        }

        [Theory]
        [InlineData(WORTH_THE_CARD - 1, false)]
        [InlineData(WORTH_THE_CARD, true)]
        public async Task The_card_on_Home_shows_from_50_MB(long bytes, bool isWorthCleaning)
        {
            _history.Save(_database.SaveFlow(new Flow { Name = "Shop" }), "Shop - 1", isDeleted: true, steps: 0);
            using (FileStream screenshot = File.OpenWrite(Directory.GetFiles(_history.FolderOf("Shop - 1")).Single()))
                screenshot.SetLength(bytes);

            CleanupStatusDto status = await CleanupOf(_database).GetStatusAsync(Ct);

            (status.Bytes, status.IsWorthCleaning).ShouldBe((bytes, isWorthCleaning));
        }

        // ================================================================
        // A cleanup
        // ================================================================

        [Fact]
        public async Task It_takes_everything_that_was_deleted_in_three_stages()
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop" });
            List<string> before = _database.EveryRow();
            _history.Save(shop, "Shop - 1", isDeleted: true);
            _database.SaveFlow(new Flow { Name = "Checkout", IsDeleted = true, IsHidden = true });
            CleanupService cleanup = CleanupOf(_database);

            cleanup.Start().ShouldBeTrue();
            await cleanup.Completion;

            _database.EveryRow().ShouldBe(before);
            _history.Folders().ShouldBeEmpty();
            Told().Select(x => x.Stage).Distinct().ShouldBe([CleanupStageEnum.EXECUTIONS, CleanupStageEnum.FLOWS, CleanupStageEnum.SPACE]);
            Told()[^1].ShouldBeEquivalentTo(new CleanupProgressDto { Stage = CleanupStageEnum.SPACE, IsDone = true });
            Told().Count(x => x.IsDone).ShouldBe(1);
            (await cleanup.GetStatusAsync(Ct)).ShouldBeEquivalentTo(new CleanupStatusDto());
        }

        // Each stage opens the database once. What the ones before it did stays done.
        [Theory]
        [InlineData(CleanupStageEnum.EXECUTIONS, 1, 1)]
        [InlineData(CleanupStageEnum.FLOWS, 0, 1)]
        [InlineData(CleanupStageEnum.SPACE, 0, 0)]
        public async Task One_that_fails_says_where_and_why_and_the_next_takes_the_rest(CleanupStageEnum stage, int executions, int flows)
        {
            _history.Save(_database.SaveFlow(new Flow { Name = "Shop" }), "Shop - 1", isDeleted: true);
            _database.SaveFlow(new Flow { Name = "Checkout", IsDeleted = true, IsHidden = true });
            FailingDatabase failing = new FailingDatabase(_database, (int)stage, new SqliteException("database or disk is full", 13));
            CleanupService cleanup = CleanupOf(failing);

            cleanup.Start().ShouldBeTrue();
            await cleanup.Completion;

            Told()[^1].ShouldBeEquivalentTo(new CleanupProgressDto { Stage = stage, IsDone = true, Error = "database or disk is full" });
            _log.Entries.ShouldBe([$"Error: The cleanup stopped part way, at {stage}. database or disk is full"]);
            CleanupStatusDto status = await cleanup.GetStatusAsync(Ct);
            (status.ExecutionCount, status.FlowCount, status.Progress).ShouldBe((executions, flows, null));

            cleanup.Start().ShouldBeTrue();
            await cleanup.Completion;

            Told()[^1].Error.ShouldBeEmpty();
            status = await cleanup.GetStatusAsync(Ct);
            (status.ExecutionCount, status.FlowCount).ShouldBe((0, 0));
        }

        // Nobody closed the app, so Home would wait for an end that never came.
        [Fact]
        public async Task A_cancelled_query_is_an_error_like_any_other_while_the_app_is_open()
        {
            CleanupService cleanup = CleanupOf(new FailingDatabase(_database, 0, new OperationCanceledException("The query was cancelled.")));

            cleanup.Start().ShouldBeTrue();
            await cleanup.Completion;

            Told().ShouldHaveSingleItem().Error.ShouldBe("The query was cancelled.");
        }

        [Fact]
        public async Task Only_one_cleanup_goes_at_a_time()
        {
            // Held at its first word, so it is still going.
            _broadcast.HoldAt(x => true);
            CleanupService cleanup = CleanupOf(_database);

            cleanup.Start().ShouldBeTrue();
            await _broadcast.SentAsync(x => true);

            cleanup.Start().ShouldBeFalse();
            (await cleanup.GetStatusAsync(Ct)).Progress.ShouldNotBeNull().Stage.ShouldBe(CleanupStageEnum.EXECUTIONS);

            _broadcast.Release();
            await cleanup.Completion;

            cleanup.Start().ShouldBeTrue();
            await cleanup.Completion;
        }

        // ================================================================
        // Closing
        // ================================================================

        // What is left waits for the next cleanup, and nobody is there to be told of an end.
        [Fact]
        public async Task Closing_the_app_stops_it_between_two_chunks()
        {
            _history.Save(_database.SaveFlow(new Flow { Name = "Shop" }), "Shop - 1", isDeleted: true);
            List<string> before = _database.EveryRow();
            _broadcast.HoldAt(x => true);
            CleanupService cleanup = CleanupOf(_database);

            cleanup.Start().ShouldBeTrue();
            await _broadcast.SentAsync(x => true);

            Task closing = cleanup.DisposeAsync().AsTask();
            closing.IsCompleted.ShouldBeFalse();
            _broadcast.Release();
            await closing;

            _database.EveryRow().ShouldBe(before);
            Told().ShouldHaveSingleItem().IsDone.ShouldBeFalse();
            _log.Entries.ShouldBeEmpty();
        }

        [Fact]
        public async Task None_starts_once_the_app_closes()
        {
            CleanupService cleanup = CleanupOf(_database);

            await cleanup.DisposeAsync();
            await cleanup.DisposeAsync();

            cleanup.Start().ShouldBeFalse();
            _broadcast.Sent.ShouldBeEmpty();
        }

        // ================================================================
        // Private types
        // ================================================================

        // Fails once, for whoever opens it after as many others.
        private sealed class FailingDatabase : IDbContextFactory<AppDbContext>
        {
            private readonly TestDatabase _database;
            private readonly Exception _error;
            private int _left;

            public FailingDatabase(TestDatabase database, int others, Exception error)
            {
                _database = database;
                _left = others;
                _error = error;
            }

            public AppDbContext CreateDbContext()
            {
                if (_left-- == 0)
                    throw _error;

                return _database.CreateDbContext();
            }
        }
    }
}
