using Core.Enums;
using Core.Models.Database;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Tests.Shared;

namespace DataAccess.Tests
{
    /// <summary>
    /// PowerShell executes every command, so a saved Command Prompt command is handed to cmd through
    /// it, a clipboard step becomes the command it executed, and the shell column goes.
    /// </summary>
    public sealed class CommandsThroughPowerShellMigrationTests : IDisposable
    {
        private const string BEFORE = "20261203224936_AreaAspectRatio";
        private const string AFTER = "20261209215239_CommandsThroughPowerShell";

        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        [Fact]
        public void A_Command_Prompt_command_is_handed_to_cmd_as_written()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int pipe = SavedStep(flowId, 0, "SYSTEM_COMMAND", "CUSTOM", "CMD", @"dir ""C:\Program Files"" | findstr /i ""x"" > out.txt && echo %USERNAME%");
            int chain = SavedStep(flowId, 1, "SYSTEM_COMMAND", "CUSTOM", "CMD", "del /q C:\\export\\* & exit 3");
            MigrateTo(AFTER);

            ReadCommand(pipe).ShouldBe(@"cmd /c 'dir ""C:\Program Files"" | findstr /i ""x"" > out.txt && echo %USERNAME%'");
            ReadCommand(chain).ShouldBe("cmd /c 'del /q C:\\export\\* & exit 3'");
        }

        // PowerShell ends a single-quoted string at each of them, and reads two in a row as one.
        [Fact]
        public void The_quotes_that_would_end_PowerShell_s_string_are_doubled()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int straight = SavedStep(flowId, 0, "SYSTEM_COMMAND", "CUSTOM", "CMD", "echo it's done");
            int curly = SavedStep(flowId, 1, "SYSTEM_COMMAND", "CUSTOM", "CMD", "echo ‘left’ ‚low‛");
            MigrateTo(AFTER);

            ReadCommand(straight).ShouldBe("cmd /c 'echo it''s done'");
            ReadCommand(curly).ShouldBe("cmd /c 'echo ‘‘left’’ ‚‚low‛‛'");
        }

        [Fact]
        public void Every_other_value_stays_as_it_was()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int powerShell = SavedStep(flowId, 0, "SYSTEM_COMMAND", "CUSTOM", "POWERSHELL", "Get-Process 'game' | Stop-Process");
            int empty = SavedStep(flowId, 1, "SYSTEM_COMMAND", "CUSTOM", "CMD", "");
            int blank = SavedStep(flowId, 2, "SYSTEM_COMMAND", "CUSTOM", "CMD", "   ");
            int kill = SavedStep(flowId, 3, "SYSTEM_COMMAND", "KILL_PROCESS", "CMD", "chrome.exe");
            int launch = SavedStep(flowId, 4, "SYSTEM_COMMAND", "LAUNCH_APP", "CMD", @"""C:\Program Files\App\app.exe"" --flag");
            int wait = SavedStep(flowId, 5, "WAIT", "CUSTOM", "CMD", "left from a command");
            MigrateTo(AFTER);

            ReadCommand(powerShell).ShouldBe("Get-Process 'game' | Stop-Process");
            ReadCommand(empty).ShouldBe("");
            ReadCommand(blank).ShouldBe("   ");
            ReadCommand(kill).ShouldBe("chrome.exe");
            ReadCommand(launch).ShouldBe(@"""C:\Program Files\App\app.exe"" --flag");
            ReadCommand(wait).ShouldBe("left from a command");
        }

        // Read clipboard's is not handed to cmd, though the step was saved with cmd's shell.
        [Fact]
        public void A_clipboard_step_becomes_the_PowerShell_command_it_executed()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int read = SavedStep(flowId, 0, "SYSTEM_COMMAND", "READ_CLIPBOARD", "CMD", "");
            int write = SavedStep(flowId, 1, "SYSTEM_COMMAND", "WRITE_CLIPBOARD", "POWERSHELL", "it's {{Order}}");
            int wait = SavedStep(flowId, 2, "WAIT", "WRITE_CLIPBOARD", "CMD", "left from a command");
            MigrateTo(AFTER);

            ReadStep(read).ShouldBe((ShellCommandModeEnum.CUSTOM, "Get-Clipboard"));
            ReadStep(write).ShouldBe((ShellCommandModeEnum.CUSTOM, "Set-Clipboard -Value 'it''s {{Order}}'"));
            ReadStep(wait).ShouldBe((ShellCommandModeEnum.CUSTOM, "left from a command"));
        }

        [Fact]
        public void A_step_no_longer_has_a_shell()
        {
            MigrateTo(AFTER);

            using AppDbContext db = _database.CreateDbContext();
            db.Database
                .SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM pragma_table_info('FlowSteps') WHERE name = 'ShellType'")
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

        private int SavedFlow()
        {
            using AppDbContext db = _database.CreateDbContext();

            return OldRows.Flow(db, "Export");
        }

        // As SQL: the table still has the shell, which the model has not.
        private int SavedStep(int flowId, int orderNumber, string flowStepType, string mode, string shellType, string value)
        {
            using AppDbContext db = _database.CreateDbContext();

            return OldRows.StepWithShell(db, flowId, flowStepType, orderNumber, mode, shellType, value);
        }

        private string ReadCommand(int id)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowSteps.Where(x => x.Id == id).Select(x => x.ShellCommandValue).Single();
        }

        private (ShellCommandModeEnum Mode, string Value) ReadStep(int id)
        {
            using AppDbContext db = _database.CreateDbContext();

            FlowStep step = db.FlowSteps
                .Where(x => x.Id == id)
                .Select(x => new FlowStep { ShellCommandMode = x.ShellCommandMode, ShellCommandValue = x.ShellCommandValue })
                .Single();

            return (step.ShellCommandMode, step.ShellCommandValue);
        }
    }
}
