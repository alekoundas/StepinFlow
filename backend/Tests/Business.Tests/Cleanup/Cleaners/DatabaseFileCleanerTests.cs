using Business.Cleanup;
using Business.Cleanup.Cleaners;
using Core.Models.Database;
using Core.Enums;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tests.Shared;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Cleanup.Cleaners
{
    /// <summary>The space the deletes left in the database's file, given back to the disk.</summary>
    public sealed class DatabaseFileCleanerTests : IDisposable
    {
        private const int CHUNK = 2_000;

        // A page has 4 KB, so its pages are more than two chunks.
        private const int PICTURE_BYTES = 20 * 1024 * 1024;

        private readonly string _folder = Directory.CreateTempSubdirectory("stepinflow-cleanup-").FullName;
        private readonly TestDatabase _database;
        private readonly TestLog _log = new TestLog("Business");
        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();
        private readonly CleanupProgress _progress;

        public DatabaseFileCleanerTests()
        {
            _database = TestDatabase.InFile(FilePath);
            _progress = new CleanupProgress(_broadcast, new HurryingClock());
        }

        private string FilePath
        {
            get { return Path.Combine(_folder, "cleanup.db"); }
        }

        public void Dispose()
        {
            _database.Dispose();
            Directory.Delete(_folder, recursive: true);
        }

        private DatabaseFileCleaner CleanerOf(TestDatabase database)
        {
            return new DatabaseFileCleaner(database, new LoggerFactory([_log]).CreateLogger<DatabaseFileCleaner>());
        }

        private List<(CleanupStageEnum Stage, long Done, long Total)> Told()
        {
            return _broadcast.Sent.Select(x => (CleanupProgressDto)x.Payload!).Select(x => (x.Stage, x.Done, x.Total)).ToList();
        }

        private static async Task<long> FreePagesAsync(TestDatabase database)
        {
            await using AppDbContext db = database.CreateDbContext();

            return await AppDbContextInitialize.FreePageCountAsync(db, Ct);
        }

        // A flow with one large picture, saved and deleted.
        private static async Task<long> LeaveFreePagesAsync(TestDatabase database)
        {
            database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [new FlowTemplate { TemplateImage = new byte[PICTURE_BYTES] }] });
            await using (AppDbContext db = database.CreateDbContext())
                await db.Flows.ExecuteDeleteAsync(Ct);

            return await FreePagesAsync(database);
        }

        // The write-ahead log holds as much again until it is emptied.
        [Fact]
        public async Task The_free_pages_go_back_to_the_disk_a_chunk_at_a_time()
        {
            long free = await LeaveFreePagesAsync(_database);
            free.ShouldBeInRange((2 * CHUNK) + 1, 3 * CHUNK);
            new FileInfo(FilePath + "-wal").Length.ShouldBeGreaterThan(PICTURE_BYTES);

            await CleanerOf(_database).CleanAsync(_progress, Ct);

            (await FreePagesAsync(_database)).ShouldBe(0);
            new FileInfo(FilePath).Length.ShouldBeLessThan(PICTURE_BYTES / 4);
            new FileInfo(FilePath + "-wal").Length.ShouldBe(0);
            Told().ShouldBe([(CleanupStageEnum.SPACE, 0, free), (CleanupStageEnum.SPACE, CHUNK, free), (CleanupStageEnum.SPACE, 2 * CHUNK, free), (CleanupStageEnum.SPACE, free, free)]);
            _log.Entries.ShouldBeEmpty();
        }

        // Its free pages are used again, so nothing is lost by leaving them.
        [Fact]
        public async Task A_database_that_cannot_give_pages_back_keeps_them()
        {
            using TestDatabase database = new TestDatabase();
            long free = await LeaveFreePagesAsync(database);

            await CleanerOf(database).CleanAsync(_progress, Ct);

            (await FreePagesAsync(database)).ShouldBe(free);
            Told().ShouldBe([(CleanupStageEnum.SPACE, 0, free)]);
        }

        [Fact]
        public async Task The_pages_left_when_it_was_stopped_go_with_the_next_cleanup()
        {
            long free = await LeaveFreePagesAsync(_database);
            using CancellationTokenSource closing = new CancellationTokenSource();
            _broadcast.HoldAt(x => x is CleanupProgressDto { Done: CHUNK });

            Task cleaning = CleanerOf(_database).CleanAsync(_progress, closing.Token);
            await _broadcast.SentAsync(x => x is CleanupProgressDto { Done: CHUNK });
            await closing.CancelAsync();
            _broadcast.Release();
            await Should.ThrowAsync<OperationCanceledException>(cleaning);
            (await FreePagesAsync(_database)).ShouldBe(free - CHUNK);

            await CleanerOf(_database).CleanAsync(_progress, Ct);

            (await FreePagesAsync(_database)).ShouldBe(0);
        }
    }
}
