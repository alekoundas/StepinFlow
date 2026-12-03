using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess.Migrations
{
    /// <summary>
    /// An area that scales with area size names the shape of its game's picture, 16:9 unless set,
    /// and a template image records the size of its game's area rather than the region it was
    /// captured in. A region with its own "Area size" inside a game's window now follows the window,
    /// so it measures on the whole game. Template images used in a region that follows a game move
    /// to the window size its region was cut from: one its game's own template images were captured
    /// at, when one fits the region's ratios to within 2 pixels, else the region's size divided by
    /// them. Those already at one of those sizes stay.
    /// </summary>
    public partial class AreaAspectRatio : Migration
    {
        private const int SNAP_PIXELS = 2;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AspectRatioWidth",
                table: "FlowAreas",
                type: "INTEGER",
                nullable: false,
                defaultValue: 16);

            migrationBuilder.AddColumn<int>(
                name: "AspectRatioHeight",
                table: "FlowAreas",
                type: "INTEGER",
                nullable: false,
                defaultValue: 9);

            // Areas go one level deep, so the parent is the game's window.
            migrationBuilder.Sql(@"
                UPDATE FlowAreas
                SET ScalesWith = NULL
                WHERE Type = 'CUSTOM' AND ScalesWith = 'AREA'
                  AND ParentFlowAreaId IN (SELECT Id FROM FlowAreas WHERE ScalesWith = 'AREA');");

            // A template image used in two regions takes the first. A pixel region's size says nothing
            // about the window's, so it takes the size most of its game's template images were captured at.
            migrationBuilder.Sql($@"
                CREATE TEMP TABLE GameSized AS
                WITH Used AS (
                    SELECT template.Id AS TemplateId, template.AuthoredFlowAreaWidth AS Width, template.AuthoredFlowAreaHeight AS Height,
                        region.ParentFlowAreaId AS GameId, region.SizingMode AS SizingMode, region.RatioWidth AS RatioWidth, region.RatioHeight AS RatioHeight,
                        ROW_NUMBER() OVER (PARTITION BY template.Id ORDER BY search.Id) AS Place
                    FROM FlowTemplates template
                    JOIN FlowStepTemplates used ON used.FlowTemplateId = template.Id
                    JOIN FlowSteps search ON search.Id = used.FlowStepId
                    JOIN FlowAreas region ON region.Id = search.FlowAreaId
                    JOIN FlowAreas game ON game.Id = region.ParentFlowAreaId
                    WHERE region.ScalesWith IS NULL AND game.ScalesWith = 'AREA'
                      AND template.AuthoredFlowAreaWidth > 0 AND template.AuthoredFlowAreaHeight > 0),
                GameSizes AS (
                    SELECT search.FlowAreaId AS GameId, template.AuthoredFlowAreaWidth AS Width, template.AuthoredFlowAreaHeight AS Height, COUNT(DISTINCT template.Id) AS Uses
                    FROM FlowSteps search
                    JOIN FlowStepTemplates used ON used.FlowStepId = search.Id
                    JOIN FlowTemplates template ON template.Id = used.FlowTemplateId
                    WHERE template.AuthoredFlowAreaWidth > 0 AND template.AuthoredFlowAreaHeight > 0
                    GROUP BY search.FlowAreaId, template.AuthoredFlowAreaWidth, template.AuthoredFlowAreaHeight),
                Moved AS (
                    SELECT used.TemplateId, used.Width, used.Height, used.GameId, used.SizingMode, used.RatioWidth, used.RatioHeight
                    FROM Used used
                    WHERE used.Place = 1
                      AND NOT EXISTS (SELECT 1 FROM GameSizes size WHERE size.GameId = used.GameId AND size.Width = used.Width AND size.Height = used.Height)),
                Snapped AS (
                    SELECT moved.TemplateId, size.Width, size.Height,
                        ROW_NUMBER() OVER (PARTITION BY moved.TemplateId
                            ORDER BY abs(size.Width * moved.RatioWidth - moved.Width) + abs(size.Height * moved.RatioHeight - moved.Height), size.Uses DESC) AS Place
                    FROM Moved moved
                    JOIN GameSizes size ON size.GameId = moved.GameId
                    WHERE moved.SizingMode = 'RATIO'
                      AND abs(size.Width * moved.RatioWidth - moved.Width) <= {SNAP_PIXELS}
                      AND abs(size.Height * moved.RatioHeight - moved.Height) <= {SNAP_PIXELS}),
                MostUsed AS (
                    SELECT moved.TemplateId, size.Width, size.Height,
                        ROW_NUMBER() OVER (PARTITION BY moved.TemplateId ORDER BY size.Uses DESC, size.Width DESC, size.Height DESC) AS Place
                    FROM Moved moved
                    JOIN GameSizes size ON size.GameId = moved.GameId
                    WHERE moved.SizingMode <> 'RATIO')
                SELECT moved.TemplateId,
                    CASE
                        WHEN snapped.TemplateId IS NOT NULL THEN snapped.Width
                        WHEN moved.SizingMode = 'RATIO' AND moved.RatioWidth > 0 AND moved.RatioHeight > 0 THEN CAST(round(moved.Width / moved.RatioWidth) AS INTEGER)
                        WHEN most.TemplateId IS NOT NULL THEN most.Width
                        ELSE moved.Width END AS Width,
                    CASE
                        WHEN snapped.TemplateId IS NOT NULL THEN snapped.Height
                        WHEN moved.SizingMode = 'RATIO' AND moved.RatioWidth > 0 AND moved.RatioHeight > 0 THEN CAST(round(moved.Height / moved.RatioHeight) AS INTEGER)
                        WHEN most.TemplateId IS NOT NULL THEN most.Height
                        ELSE moved.Height END AS Height
                FROM Moved moved
                LEFT JOIN Snapped snapped ON snapped.TemplateId = moved.TemplateId AND snapped.Place = 1
                LEFT JOIN MostUsed most ON most.TemplateId = moved.TemplateId AND most.Place = 1;");

            migrationBuilder.Sql(@"
                UPDATE FlowTemplates
                SET AuthoredFlowAreaWidth = (SELECT Width FROM GameSized WHERE TemplateId = FlowTemplates.Id),
                    AuthoredFlowAreaHeight = (SELECT Height FROM GameSized WHERE TemplateId = FlowTemplates.Id)
                WHERE Id IN (SELECT TemplateId FROM GameSized);");

            migrationBuilder.Sql("DROP TABLE GameSized;");
        }

        // A region left following its window scales as one with its own setting did before. Template
        // images keep the window's size.
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AspectRatioWidth",
                table: "FlowAreas");

            migrationBuilder.DropColumn(
                name: "AspectRatioHeight",
                table: "FlowAreas");
        }
    }
}
