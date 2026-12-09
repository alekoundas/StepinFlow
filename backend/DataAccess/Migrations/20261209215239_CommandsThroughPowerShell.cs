using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess.Migrations
{
    /// <summary>
    /// A command has no shell of its own any more: PowerShell executes every one. A saved Command
    /// Prompt command is handed to cmd through it, as cmd /c '&lt;command&gt;'. cmd /c --% would keep
    /// the command as written too, but PowerShell still reads |, &amp;&amp; and || after --%, and
    /// those commands would fail. Read clipboard and Write clipboard go, and their steps become the
    /// PowerShell commands they executed, Get-Clipboard and Set-Clipboard.
    /// </summary>
    public partial class CommandsThroughPowerShell : Migration
    {
        // The value inside a single-quoted PowerShell string, which ends at ' and at the curly quotes
        // ‘ ’ ‚ ‛, and reads two in a row as one.
        private const string QUOTED_VALUE = "REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(ShellCommandValue, '''', ''''''), '‘', '‘‘'), '’', '’’'), '‚', '‚‚'), '‛', '‛‛')";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($@"
                UPDATE FlowSteps
                SET ShellCommandValue = 'cmd /c ''' || {QUOTED_VALUE} || ''''
                WHERE FlowStepType = 'SYSTEM_COMMAND' AND ShellCommandMode = 'CUSTOM' AND ShellType = 'CMD'
                  AND TRIM(ShellCommandValue) <> '';");

            // After the cmd commands, which they are not. A step of another type keeps its value, and
            // takes a mode that still exists.
            migrationBuilder.Sql($@"
                UPDATE FlowSteps
                SET ShellCommandValue = 'Get-Clipboard'
                WHERE FlowStepType = 'SYSTEM_COMMAND' AND ShellCommandMode = 'READ_CLIPBOARD';

                UPDATE FlowSteps
                SET ShellCommandValue = 'Set-Clipboard -Value ''' || {QUOTED_VALUE} || ''''
                WHERE FlowStepType = 'SYSTEM_COMMAND' AND ShellCommandMode = 'WRITE_CLIPBOARD';

                UPDATE FlowSteps
                SET ShellCommandMode = 'CUSTOM'
                WHERE ShellCommandMode IN ('READ_CLIPBOARD', 'WRITE_CLIPBOARD');");

            migrationBuilder.DropColumn(
                name: "ShellType",
                table: "FlowSteps");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Every command is a PowerShell one by now, the converted ones included.
            migrationBuilder.AddColumn<string>(
                name: "ShellType",
                table: "FlowSteps",
                type: "TEXT",
                nullable: false,
                defaultValue: "POWERSHELL");
        }
    }
}
