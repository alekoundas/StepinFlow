using Core.Models.Database;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Tests.Shared;

namespace DataAccess.Tests
{
    public sealed class DeletesWaitForCleanupMigrationTests : IDisposable
    {
        private const string BEFORE = "20261117101522_ResizeWindowInside";
        private const string AFTER = "20261127011845_DeletesWaitForCleanup";

        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        // Each row distinct, so one written over another would show.
        [Fact]
        public void Every_flow_and_execution_comes_through_and_none_is_deleted()
        {
            MigrateTo(BEFORE);

            int executionId;
            using (AppDbContext db = _database.CreateDbContext())
            {
                OldRows.Flow(db, "Login");
                int firestoneId = OldRows.Flow(db, "Firestone", isSubFlow: true);

                db.Database.ExecuteSqlRaw(@"
                    INSERT INTO Executions (Status, HistoryLevel, StepCount, CsvRowIndex, ErrorMessage, FlowStructureHash, FlowId, CreatedOn)
                    VALUES ('COMPLETED', 'STEPS', 4, 0, '', 'hash', {0}, '2026-11-20');", firestoneId);

                executionId = db.Executions.Max(x => x.Id);
            }

            MigrateTo(AFTER);

            using AppDbContext after = _database.CreateDbContext();
            List<Flow> flows = after.Flows.OrderBy(x => x.Id).ToList();
            flows.Select(x => x.Name).ShouldBe(["Login", "Firestone"]);
            flows.Select(x => x.IsSubFlow).ShouldBe([false, true]);
            flows.ShouldAllBe(x => !x.IsDeleted);

            Execution execution = after.Executions.ShouldHaveSingleItem();
            (execution.Id, execution.StepCount, execution.IsDeleted).ShouldBe((executionId, 4, false));
        }

        // A deleted flow keeps its Id until the cleanup, and a branch that has it brings it back.
        [Fact]
        public void Only_the_live_flows_need_an_Id_of_their_own()
        {
            using AppDbContext db = _database.CreateDbContext();
            Guid publicId = Guid.NewGuid();

            db.Flows.Add(new Flow { Name = "Login", PublicId = publicId, IsDeleted = true, IsHidden = true });
            db.Flows.Add(new Flow { Name = "Login", PublicId = publicId });
            db.SaveChanges();

            db.Flows.Add(new Flow { Name = "Login again", PublicId = publicId });
            Should.Throw<DbUpdateException>(() => db.SaveChanges());
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void MigrateTo(string migration)
        {
            using AppDbContext db = _database.CreateDbContext();
            db.GetService<IMigrator>().Migrate(migration);
        }
    }
}
