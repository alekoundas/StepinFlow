using Core.Models.Database;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using static Tests.Shared.TestToken;

namespace DataAccess.Tests
{
    /// <summary>The mode lives in the file, so it needs a file: a database in memory has no log to write ahead to.</summary>
    public sealed class WriteAheadLogTests : IDisposable
    {
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        private readonly string _file = Path.Combine(Path.GetTempPath(), "sflw-wal-" + Guid.NewGuid().ToString("N")[..8] + ".db");
        private readonly DbContextOptions<AppDbContext> _options;

        public WriteAheadLogTests()
        {
            _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_file}").Options;
        }

        public void Dispose()
        {
            using (AppDbContext db = new AppDbContext(_options))
                SqliteConnection.ClearPool((SqliteConnection)db.Database.GetDbConnection());

            foreach (string path in new[] { _file, _file + "-wal", _file + "-shm" })
                File.Delete(path);
        }

        private void Prepare()
        {
            using AppDbContext db = new AppDbContext(_options);
            AppDbContextInitialize.SetWALMode(db);
            AppDbContextInitialize.Migrate(db);
        }

        private string JournalMode()
        {
            using SqliteConnection connection = new SqliteConnection($"Data Source={_file};Pooling=False");
            connection.Open();

            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode;";
            return (string)command.ExecuteScalar()!;
        }

        // A read left open on a connection of its own, then a save it does not see: the -wal holds
        // what the reader may still need, so it cannot be emptied until the reader is done.
        private SqliteConnection ReadingWhileASaveGoesIn()
        {
            SqliteConnection reader = new SqliteConnection($"Data Source={_file};Pooling=False");
            reader.Open();
            Execute(reader, "BEGIN; SELECT COUNT(*) FROM Flows;");

            using AppDbContext db = new AppDbContext(_options);
            db.Flows.Add(new Flow { Name = "Firestone", PublicId = Guid.NewGuid() });
            db.SaveChanges();

            return reader;
        }

        private static void Execute(SqliteConnection connection, string sql)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        [Fact]
        public void A_database_is_switched_to_the_write_ahead_log_and_a_later_connection_finds_it_so()
        {
            Prepare();

            JournalMode().ShouldBe("wal");
        }

        // Every start asks again, as the app does.
        [Fact]
        public void Asking_again_on_a_database_already_switched_changes_nothing()
        {
            Prepare();
            Prepare();

            JournalMode().ShouldBe("wal");
        }

        [Fact]
        public async Task Emptying_the_wal_waits_for_a_reader_to_finish()
        {
            Prepare();
            using SqliteConnection reader = ReadingWhileASaveGoesIn();

            await using AppDbContext db = new AppDbContext(_options);
            Task<bool> emptying = AppDbContextInitialize.EmptyWALAsync(db, Ct);

            await Task.Delay(300, Ct);
            emptying.IsCompleted.ShouldBeFalse();
            new FileInfo(_file + "-wal").Length.ShouldBeGreaterThan(0);

            Execute(reader, "COMMIT;");

            (await emptying.WaitAsync(LONG_ENOUGH, Ct)).ShouldBeTrue();
            new FileInfo(_file + "-wal").Length.ShouldBe(0);
        }

        [Fact]
        public async Task Emptying_the_wal_stops_when_cancelled()
        {
            Prepare();
            using SqliteConnection reader = ReadingWhileASaveGoesIn();
            using CancellationTokenSource closing = CancellationTokenSource.CreateLinkedTokenSource(Ct);

            await using AppDbContext db = new AppDbContext(_options);
            Task<bool> emptying = AppDbContextInitialize.EmptyWALAsync(db, closing.Token);
            await closing.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(emptying.WaitAsync(LONG_ENOUGH, Ct));
        }
    }
}
