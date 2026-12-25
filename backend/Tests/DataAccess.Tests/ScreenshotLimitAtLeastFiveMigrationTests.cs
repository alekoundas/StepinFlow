using Core.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Tests.Shared;

namespace DataAccess.Tests
{
    /// <summary>
    /// The least screenshots an execution keeps went from 0 to 5. A stored limit below it is raised,
    /// one at or above it stays, and no other setting is touched.
    /// </summary>
    public sealed class ScreenshotLimitAtLeastFiveMigrationTests : IDisposable
    {
        private const string BEFORE = "20261129172622_DropFlowStructureHash";
        private const string AFTER = "20261129172654_ScreenshotLimitAtLeastFive";

        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        [Theory]
        [InlineData("0", "5")]
        [InlineData("4", "5")]
        [InlineData("5", "5")]
        [InlineData("50", "50")]
        public void A_limit_below_five_is_raised_to_five(string stored, string migrated)
        {
            MigrateTo(BEFORE);
            using (AppDbContext db = _database.CreateDbContext())
            {
                db.Database.ExecuteSqlRaw(@"
                    INSERT INTO AppSettings (Key, Value)
                    VALUES ('EXECUTION_SCREENSHOT_LIMIT', {0}), ('AI_OLLAMA_CONTEXT_LENGTH', '3');", stored);
            }

            MigrateTo(AFTER);

            using AppDbContext after = _database.CreateDbContext();
            after.AppSettings.Single(x => x.Key == AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT).Value.ShouldBe(migrated);
            after.AppSettings.Single(x => x.Key == AppSettingKeyEnum.AI_OLLAMA_CONTEXT_LENGTH).Value.ShouldBe("3");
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
