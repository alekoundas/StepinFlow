using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace DataAccess.Tests
{
    /// <summary>
    /// The update of the database as a new version of the app starts on it, also after a start that
    /// was cut short. What a migration does to the rows is tested in a class of its own.
    /// </summary>
    public sealed class MigrateTests : IDisposable
    {
        // Of the two after it, the first makes the table of the steps again and the second deletes steps.
        private const string BEFORE = "20261203224936_AreaAspectRatio";
        private const string MAKES_A_TABLE_AGAIN = "20261209215239_CommandsThroughPowerShell";

        private readonly TestDatabase _database = new TestDatabase();
        private readonly AppDbContext _db;

        public MigrateTests()
        {
            _db = _database.CreateDbContext();
        }

        public void Dispose()
        {
            _db.Dispose();
            _database.Dispose();
        }

        [Fact]
        public void A_new_database_is_the_same_as_EF_makes_it()
        {
            using SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            using AppDbContext byEF = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
            byEF.Database.Migrate();

            Schema(_db).ShouldBe(Schema(byEF));
        }

        // Its last line fails, when EF's own way has already saved the rest of it.
        [Fact]
        public void One_cut_short_changes_nothing_and_the_next_start_finishes_it()
        {
            GoBack();
            List<string> before = Schema(_db);
            _db.Database.ExecuteSqlRaw($"CREATE TRIGGER CutShort BEFORE INSERT ON __EFMigrationsHistory WHEN NEW.MigrationId = '{MAKES_A_TABLE_AGAIN}' BEGIN SELECT RAISE(ABORT, 'Cut short'); END;");

            Should.Throw<SqliteException>(() => AppDbContextInitialize.Migrate(_db)).Message.ShouldContain("Cut short");

            _db.Database.ExecuteSqlRaw("DROP TRIGGER CutShort;");
            Schema(_db).ShouldBe(before);
            StepNames().ShouldBe(["Shut down", "Failure", "Still on", "Loop", "Wait"]);

            AppDbContextInitialize.Migrate(_db);
            _db.Database.GetPendingMigrations().ShouldBeEmpty();
            StepNames().ShouldBe(["Shut down", "Loop", "Wait"]);
        }

        // EF's own way locks the database with a row, and waits without end for one that a killed start left.
        [Fact]
        public async Task A_lock_that_an_earlier_version_left_does_not_stop_it()
        {
            GoBack();
            _db.Database.ExecuteSqlRaw("INSERT INTO __EFMigrationsLock (Id, Timestamp) VALUES (1, '2026-12-24');");

            await Task.Run(() => AppDbContextInitialize.Migrate(_db), Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);

            _db.Database.GetPendingMigrations().ShouldBeEmpty();
        }

        // Foreign keys have to be off while a table is made again, and back for the migration after it.
        [Fact]
        public void What_stood_under_a_deleted_step_goes_with_it_and_nothing_else_does()
        {
            GoBack();

            AppDbContextInitialize.Migrate(_db);

            StepNames().ShouldBe(["Shut down", "Loop", "Wait"]);
        }

        // Such a migration has no foreign keys at all, so what stood under a row it deletes would stay.
        [Fact]
        public void None_that_makes_a_table_again_deletes_rows_too()
        {
            IMigrator migrator = _db.GetService<IMigrator>();
            string? previous = null;

            foreach (string migration in _db.Database.GetMigrations())
            {
                string script = migrator.GenerateScript(previous, migration);
                if (script.Contains("PRAGMA foreign_keys = 0", StringComparison.Ordinal))
                    script.ShouldNotContain("DELETE FROM", customMessage: $"{migration} has to be two migrations.");

                previous = migration;
            }
        }

        // As when a branch with an older migration is merged after a newer one was applied.
        [Fact]
        public void One_older_than_the_last_applied_is_applied_and_the_newer_ones_stay()
        {
            List<string> before = Schema(_db);
            _db.Database.ExecuteSqlRaw("DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%_ScreenshotLimitAtLeastFive';");

            AppDbContextInitialize.Migrate(_db);

            Schema(_db).ShouldBe(before);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // A shutdown has no branches after the second of the two, so its Failure is what that deletes.
        private void GoBack()
        {
            _db.GetService<IMigrator>().Migrate(BEFORE);

            int flowId = OldRows.Flow(_db, "Good night");
            int shutdownId = SavedStep(flowId, null, "SYSTEM_COMMAND", "Shut down", "SHUTDOWN_IN", "60");
            int failureId = SavedStep(flowId, shutdownId, "FAILURE", "Failure");
            SavedStep(flowId, failureId, "NOTIFY", "Still on");
            int loopId = SavedStep(flowId, null, "LOOP", "Loop");
            SavedStep(flowId, loopId, "WAIT", "Wait");
        }

        private int SavedStep(int flowId, int? parentId, string flowStepType, string name, string shellCommandMode = "CUSTOM", string shellCommandValue = "")
        {
            int id = OldRows.StepWithShell(_db, flowId, flowStepType, 0, shellCommandMode, "POWERSHELL", shellCommandValue);
            _db.Database.ExecuteSqlRaw("UPDATE FlowSteps SET Name = {0}, ParentFlowStepId = {1}, FlowId = IIF({1} IS NULL, FlowId, NULL) WHERE Id = {2};", name, parentId!, id);

            return id;
        }

        private List<string> StepNames()
        {
            return _db.Database.SqlQueryRaw<string>("SELECT Name AS Value FROM FlowSteps ORDER BY Id").ToList();
        }

        // Every table and index as SQLite describes it, and the migrations applied.
        private static List<string> Schema(AppDbContext db)
        {
            return db.Database
                .SqlQueryRaw<string>(@"
                    SELECT name || ' ' || COALESCE(sql, '') AS Value FROM sqlite_master WHERE name <> '__EFMigrationsLock'
                    UNION ALL
                    SELECT MigrationId || ' ' || ProductVersion FROM __EFMigrationsHistory
                    ORDER BY 1")
                .ToList();
        }
    }
}
