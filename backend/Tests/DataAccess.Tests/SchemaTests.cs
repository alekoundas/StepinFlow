using Core.Enums;
using Core.Models.Database;

using Microsoft.EntityFrameworkCore;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace DataAccess.Tests
{
    /// <summary>
    /// Test what the database itself guarantees: 
    /// 1) the migrations are applied
    /// 2) migrations match the model
    /// 3) delete does whats expected.
    /// </summary>
    public sealed class SchemaTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        // ================================================================
        // Migrations
        // ================================================================

        [Fact]
        public void Every_migration_applies_to_an_empty_database()
        {
            using AppDbContext db = _database.CreateDbContext();

            db.Database.GetPendingMigrations().ShouldBeEmpty();
            db.Database.GetAppliedMigrations().ShouldBe(db.Database.GetMigrations());
        }

        // An entity changed and nobody added a migration: the app would start against a schema
        // that is missing a column.
        [Fact]
        public void The_model_has_no_change_without_a_migration()
        {
            using AppDbContext db = _database.CreateDbContext();

            db.Database.HasPendingModelChanges().ShouldBeFalse();
        }

        // ================================================================
        // Deletes
        // ================================================================

        private sealed record Seeded(int FlowId, int AreaId, int ChildAreaId, int PointId, int SearchId, int ClickId, int TemplateId, int ExecutionStepId);

        private Seeded Seed()
        {
            FlowArea area = new FlowArea { Name = "Browser", Type = FlowAreaTypeEnum.APPLICATION };
            FlowArea child = new FlowArea { Name = "Header", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowArea = area };
            FlowPoint point = new FlowPoint { Name = "Menu", FlowArea = area };
            Flow flow = new Flow { Name = "Login", FlowAreas = [area, child], FlowPoints = [point] };

            FlowStepTemplate template = new FlowStepTemplate { FlowTemplate = new FlowTemplate { Flow = flow, Name = "button" } };
            FlowStep search = new FlowStep { Name = "Find", FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, FlowArea = area, FlowStepTemplates = [template] };
            FlowStep click = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, ParentFlowStep = search, FlowPoint = point, FlowPointEnd = point, FlowStepReference = search };
            int flowId = _database.SaveFlow(flow, search, click);

            ExecutionStep executed = new ExecutionStep { FlowStepId = search.Id, Name = "Find", FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE };
            _database.SaveExecution(new Execution { FlowId = flowId }, executed);

            return new Seeded(flowId, area.Id, child.Id, point.Id, search.Id, click.Id, template.Id, executed.Id);
        }

        [Fact]
        public async Task Deleting_an_area_clears_it_from_the_steps_and_keeps_the_steps()
        {
            Seeded seeded = Seed();
            await using AppDbContext db = _database.CreateDbContext();

            await db.FlowAreas.Where(x => x.Id == seeded.AreaId).ExecuteDeleteAsync(Ct);

            FlowStep search = await db.FlowSteps.AsNoTracking().SingleAsync(x => x.Id == seeded.SearchId, Ct);
            search.FlowAreaId.ShouldBeNull();
        }

        [Fact]
        public async Task Deleting_an_area_detaches_the_regions_inside_it_rather_than_deleting_them()
        {
            Seeded seeded = Seed();
            await using AppDbContext db = _database.CreateDbContext();

            await db.FlowAreas.Where(x => x.Id == seeded.AreaId).ExecuteDeleteAsync(Ct);

            FlowArea child = await db.FlowAreas.AsNoTracking().SingleAsync(x => x.Id == seeded.ChildAreaId, Ct);
            child.ParentFlowAreaId.ShouldBeNull();
        }

        [Fact]
        public async Task Deleting_a_point_clears_both_ends_of_the_steps_that_used_it()
        {
            Seeded seeded = Seed();
            await using AppDbContext db = _database.CreateDbContext();

            await db.FlowPoints.Where(x => x.Id == seeded.PointId).ExecuteDeleteAsync(Ct);

            FlowStep click = await db.FlowSteps.AsNoTracking().SingleAsync(x => x.Id == seeded.ClickId, Ct);
            (click.FlowPointId, click.FlowPointEndId).ShouldBe((null, null));
        }

        [Fact]
        public async Task Deleting_a_step_takes_its_children_and_templates_with_it()
        {
            Seeded seeded = Seed();
            await using AppDbContext db = _database.CreateDbContext();

            await db.FlowSteps.Where(x => x.Id == seeded.SearchId).ExecuteDeleteAsync(Ct);

            (await db.FlowSteps.AnyAsync(x => x.Id == seeded.ClickId, Ct)).ShouldBeFalse();
            (await db.FlowStepTemplates.AnyAsync(x => x.Id == seeded.TemplateId, Ct)).ShouldBeFalse();
        }

        // History is keyed on the step's name, so a re-import keeps the trend as long as the name does.
        [Fact]
        public async Task Deleting_a_step_keeps_the_history_of_what_it_did()
        {
            Seeded seeded = Seed();
            await using AppDbContext db = _database.CreateDbContext();

            await db.FlowSteps.Where(x => x.Id == seeded.SearchId).ExecuteDeleteAsync(Ct);

            ExecutionStep executed = await db.ExecutionSteps.AsNoTracking().SingleAsync(x => x.Id == seeded.ExecutionStepId, Ct);
            executed.FlowStepId.ShouldBeNull();
            executed.Name.ShouldBe("Find");
        }
    }
}
