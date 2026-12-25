using Core.Enums;
using Core.Models.Database;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Tests.Shared;

namespace DataAccess.Tests
{
    public sealed class AreaAspectRatioMigrationTests : IDisposable
    {
        private const string BEFORE = "20261129172654_ScreenshotLimitAtLeastFive";
        private const string AFTER = "20261203224936_AreaAspectRatio";

        // Firestone's research missions region, cut from its 1753 x 909 window as 1571 x 640.
        private const float RESEARCH_WIDTH = 0.8967f;
        private const float RESEARCH_HEIGHT = 0.7041f;

        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        [Fact]
        public void Every_area_takes_16_9()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int window = SavedArea(flowId, "Firestone", FlowAreaTypeEnum.APPLICATION, "AREA");
            int browser = SavedArea(flowId, "Browser", FlowAreaTypeEnum.APPLICATION, "DPI");
            MigrateTo(AFTER);

            ReadArea(window).ShouldBe(("AREA", 16, 9));
            ReadArea(browser).ShouldBe(("DPI", 16, 9));
        }

        [Fact]
        public void A_region_with_its_own_area_size_in_a_game_s_window_follows_the_window()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int window = SavedArea(flowId, "Firestone", FlowAreaTypeEnum.APPLICATION, "AREA");
            int region = SavedArea(flowId, "Research missions", FlowAreaTypeEnum.CUSTOM, "AREA", window, "RATIO", RESEARCH_WIDTH, RESEARCH_HEIGHT);
            MigrateTo(AFTER);

            ReadArea(region).ShouldBe((null, 16, 9));
            ReadArea(window).ShouldBe(("AREA", 16, 9));
        }

        // A canvas in a browser tab is a game of its own.
        [Fact]
        public void A_region_with_its_own_area_size_in_a_DPI_window_keeps_it_and_its_template_images_sizes()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int browser = SavedArea(flowId, "Browser", FlowAreaTypeEnum.APPLICATION, "DPI");
            int canvas = SavedArea(flowId, "Game", FlowAreaTypeEnum.CUSTOM, "AREA", browser, "RATIO", 0.8f, 0.7f);
            SavedSearch(flowId, browser, (1920, 1080));
            List<int> captured = SavedSearch(flowId, canvas, (1536, 756));
            MigrateTo(AFTER);

            ReadArea(canvas).ShouldBe(("AREA", 16, 9));
            ReadSizes(captured).ShouldBe([(1536, 756)]);
        }

        [Fact]
        public void Template_images_captured_in_the_region_move_to_the_window_size_its_game_s_template_images_were_captured_at()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int window = SavedArea(flowId, "Firestone", FlowAreaTypeEnum.APPLICATION, "AREA");
            int region = SavedArea(flowId, "Research missions", FlowAreaTypeEnum.CUSTOM, "AREA", window, "RATIO", RESEARCH_WIDTH, RESEARCH_HEIGHT);
            List<int> inWindow = SavedSearch(flowId, window, (1753, 909), (1753, 909));
            List<int> inRegion = SavedSearch(flowId, region, (1571, 640), (1571, 640), (1753, 909));
            MigrateTo(AFTER);

            ReadSizes(inRegion).ShouldBe([(1753, 909), (1753, 909), (1753, 909)]);
            ReadSizes(inWindow).ShouldBe([(1753, 909), (1753, 909)]);
        }

        [Fact]
        public void A_region_that_already_followed_its_window_moves_its_template_images_too()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int window = SavedArea(flowId, "Firestone", FlowAreaTypeEnum.APPLICATION, "AREA");
            int region = SavedArea(flowId, "Research missions", FlowAreaTypeEnum.CUSTOM, null, window, "RATIO", RESEARCH_WIDTH, RESEARCH_HEIGHT);
            SavedSearch(flowId, window, (1753, 909));
            List<int> inRegion = SavedSearch(flowId, region, (1571, 640));
            MigrateTo(AFTER);

            ReadSizes(inRegion).ShouldBe([(1753, 909)]);
        }

        [Fact]
        public void With_no_size_of_its_game_s_to_take_it_takes_the_region_s_size_divided_by_its_ratios()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int window = SavedArea(flowId, "Game", FlowAreaTypeEnum.APPLICATION, "AREA");
            int region = SavedArea(flowId, "Bottom bar", FlowAreaTypeEnum.CUSTOM, null, window, "RATIO", 0.5f, 0.25f);
            List<int> inRegion = SavedSearch(flowId, region, (640, 270));
            MigrateTo(AFTER);

            ReadSizes(inRegion).ShouldBe([(1280, 1080)]);
        }

        // Its size in pixels says nothing about the window's.
        [Fact]
        public void A_pixel_region_takes_the_size_most_of_its_game_s_template_images_were_captured_at()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int window = SavedArea(flowId, "Game", FlowAreaTypeEnum.APPLICATION, "AREA");
            int region = SavedArea(flowId, "Minimap", FlowAreaTypeEnum.CUSTOM, null, window, "ABSOLUTE_PX", 0f, 0f, 400, 300);
            SavedSearch(flowId, window, (1753, 909), (1753, 909), (1280, 720));
            List<int> inRegion = SavedSearch(flowId, region, (400, 300));
            MigrateTo(AFTER);

            ReadSizes(inRegion).ShouldBe([(1753, 909)]);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void MigrateTo(string migration)
        {
            using AppDbContext db = _database.CreateDbContext();
            db.GetService<IMigrator>().Migrate(migration);
        }

        private int SavedFlow()
        {
            using AppDbContext db = _database.CreateDbContext();

            return OldRows.Flow(db, "Firestone");
        }

        // As SQL: the table does not have the aspect ratio yet, which the model has.
        private int SavedArea(int flowId, string name, FlowAreaTypeEnum type, string? scalesWith, int? parentId = null, string sizingMode = "ABSOLUTE_PX",
            float ratioWidth = 0f, float ratioHeight = 0f, int width = 0, int height = 0)
        {
            using AppDbContext db = _database.CreateDbContext();

            return OldRows.AreaWithBorders(db, flowId, name, type.ToString(), true, scalesWith, parentId, sizingMode, ratioWidth, ratioHeight, width, height);
        }

        // One template image per size given, each used by the search. The steps' tables are the same
        // before and after, so the model writes them.
        private List<int> SavedSearch(int flowId, int flowAreaId, params (int Width, int Height)[] captured)
        {
            using AppDbContext db = _database.CreateDbContext();

            FlowStep step = new FlowStep
            {
                FlowId = flowId,
                RootId = flowId,
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                FlowAreaId = flowAreaId,
                Name = $"Find in area {flowAreaId}",
                FlowStepTemplates = captured.Select((x, index) => new FlowStepTemplate
                {
                    OrderNumber = index,
                    Accuracy = 0.8f,
                    FlowTemplate = new FlowTemplate
                    {
                        FlowId = flowId,
                        Name = $"template-{flowAreaId}-{index}.png",
                        AuthoredFlowAreaWidth = x.Width,
                        AuthoredFlowAreaHeight = x.Height,
                        AuthoredDpi = 120,
                    },
                }).ToList(),
            };
            db.FlowSteps.Add(step);
            db.SaveChanges();

            return step.FlowStepTemplates.Select(x => x.FlowTemplate.Id).ToList();
        }

        private (string? ScalesWith, int AspectRatioWidth, int AspectRatioHeight) ReadArea(int id)
        {
            using AppDbContext db = _database.CreateDbContext();

            FlowArea area = db.FlowAreas.AsNoTracking().Single(x => x.Id == id);
            return (area.ScalesWith?.ToString(), area.AspectRatioWidth, area.AspectRatioHeight);
        }

        private List<(int Width, int Height)> ReadSizes(List<int> templateIds)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowTemplates
                .AsNoTracking()
                .Where(x => templateIds.Contains(x.Id))
                .OrderBy(x => x.Id)
                .Select(x => new { x.AuthoredFlowAreaWidth, x.AuthoredFlowAreaHeight })
                .AsEnumerable()
                .Select(x => (x.AuthoredFlowAreaWidth, x.AuthoredFlowAreaHeight))
                .ToList();
        }
    }
}
