using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Tests.Shared;

namespace DataAccess.Tests
{
    /// <summary>
    /// The hash was written and never read. Dropping it can rebuild the table, and an execution's steps
    /// cascade from it, so the steps are checked as well as the row.
    /// </summary>
    public sealed class DropFlowStructureHashMigrationTests : IDisposable
    {
        private const string BEFORE = "20261127011845_DeletesWaitForCleanup";
        private const string AFTER = "20261129172622_DropFlowStructureHash";

        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        [Fact]
        public void An_execution_and_its_steps_outlive_the_column()
        {
            MigrateTo(BEFORE);
            int id = SavedExecution();
            MigrateTo(AFTER);

            using AppDbContext db = _database.CreateDbContext();
            db.Executions.Where(x => x.Id == id).Select(x => x.ErrorMessage).Single().ShouldBe("It failed");
            db.ExecutionSteps.Where(x => x.ExecutionId == id).OrderBy(x => x.Sequence).Select(x => x.Name).ToList().ShouldBe(["Find", "Click"]);

            db.Database
                .SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM pragma_table_info('Executions') WHERE name = 'FlowStructureHash'")
                .AsEnumerable()
                .Single()
                .ShouldBe(0);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void MigrateTo(string migration)
        {
            using AppDbContext db = _database.CreateDbContext();
            db.GetService<IMigrator>().Migrate(migration);
        }

        // As SQL: the table still has the column, which the model no longer has. The test database
        // starts migrated to the end, and the way down leaves IsDeleted without its default.
        private int SavedExecution()
        {
            using AppDbContext db = _database.CreateDbContext();

            int flowId = OldRows.Flow(db, "Login");

            db.Database.ExecuteSqlRaw(@"
                INSERT INTO Executions (Status, HistoryLevel, StepCount, CsvRowIndex, ErrorMessage, FlowStructureHash, IsDeleted, FlowId, CreatedOn)
                VALUES ('FAILED', 'STEPS_AND_IMAGES', 2, 0, 'It failed', 'hash', 0, {0}, '2026-11-28');", flowId);

            int id = db.Executions.Max(x => x.Id);

            db.Database.ExecuteSqlRaw(@"
                INSERT INTO ExecutionSteps (Sequence, Depth, Name, FlowStepType, Outcome, StartedOn, DurationMilliseconds, ExecutionId, CreatedOn)
                VALUES (0, 0, 'Find', 'SEARCH_IMAGE', 'SUCCESS', '2026-11-28', 10, {0}, '2026-11-28'),
                       (1, 0, 'Click', 'CURSOR_CLICK', 'SUCCESS', '2026-11-28', 10, {0}, '2026-11-28');", id);

            return id;
        }
    }
}
