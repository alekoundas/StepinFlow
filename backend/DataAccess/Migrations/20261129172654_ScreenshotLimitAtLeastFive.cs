using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class ScreenshotLimitAtLeastFive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Reads clamp a lower one to 5 already; this keeps Settings from showing what is not used.
            migrationBuilder.Sql(@"
                UPDATE AppSettings
                SET Value = '5'
                WHERE Key = 'EXECUTION_SCREENSHOT_LIMIT' AND Value GLOB '[0-9]*' AND CAST(Value AS INTEGER) < 5;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The values it raised are not known any more.
        }
    }
}
