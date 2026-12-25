using Core.Models.Database;
using DataAccess.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace DataAccess.Tests
{
    /// <summary>SQLite keeps a time without its zone. Every one is saved in UTC, so every one is read back as UTC.</summary>
    public sealed class UtcDateTimeConverterTests : IDisposable
    {
        private static readonly DateTime NOON = new DateTime(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc);

        private readonly TestDatabase _database = new TestDatabase();
        private readonly int _flowId;

        public UtcDateTimeConverterTests()
        {
            _flowId = _database.SaveFlow(new Flow { Name = "Login" });
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        [Fact]
        public async Task A_time_comes_back_as_it_was_saved_and_marked_as_utc()
        {
            int id = _database.SaveExecution(new Execution { FlowId = _flowId, CompletedAt = NOON }, new ExecutionStep { Name = "Wait", StartedOn = NOON.AddTicks(-1) });

            await using AppDbContext db = _database.CreateDbContext();
            Execution execution = await db.Executions.Include(x => x.ExecutionSteps).SingleAsync(x => x.Id == id, Ct);
            ExecutionStep step = execution.ExecutionSteps.ShouldHaveSingleItem();

            (execution.CompletedAt, step.StartedOn).ShouldBe((NOON, NOON.AddTicks(-1)));
            (execution.CreatedOn.Kind, execution.CompletedAt?.Kind, step.StartedOn.Kind).ShouldBe((DateTimeKind.Utc, DateTimeKind.Utc, DateTimeKind.Utc));
        }

        // The lists read columns, never whole rows.
        [Fact]
        public async Task A_time_picked_by_a_query_is_marked_too_and_one_that_is_empty_stays_empty()
        {
            _database.SaveExecution(new Execution { FlowId = _flowId, CompletedAt = NOON });
            _database.SaveExecution(new Execution { FlowId = _flowId });

            await using AppDbContext db = _database.CreateDbContext();
            List<DateTime?> times = await db.Executions.OrderBy(x => x.Id).Select(x => x.CompletedAt).ToListAsync(Ct);

            times.ShouldBe([NOON, null]);
            times[0]?.Kind.ShouldBe(DateTimeKind.Utc);
        }

        [Fact]
        public async Task A_time_can_still_be_searched_by()
        {
            int before = _database.SaveExecution(new Execution { FlowId = _flowId, CompletedAt = NOON.AddTicks(-1) });
            _database.SaveExecution(new Execution { FlowId = _flowId, CompletedAt = NOON });

            await using AppDbContext db = _database.CreateDbContext();

            (await db.Executions.Where(x => x.CompletedAt < NOON).Select(x => x.Id).ToListAsync(Ct)).ShouldBe([before]);
        }

        [Fact]
        public void No_column_that_holds_a_time_is_left_out()
        {
            using AppDbContext db = _database.CreateDbContext();
            List<IProperty> times = db.Model.GetEntityTypes()
                .SelectMany(x => x.GetProperties())
                .Where(x => x.ClrType == typeof(DateTime) || x.ClrType == typeof(DateTime?))
                .ToList();

            times.ShouldNotBeEmpty();
            times.ShouldAllBe(x => x.GetTypeMapping().Converter is UtcDateTimeConverter);
        }
    }
}
