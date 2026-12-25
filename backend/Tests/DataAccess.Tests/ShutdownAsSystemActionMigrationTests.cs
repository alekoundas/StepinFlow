using Core.Enums;
using Core.Models.Database;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Tests.Shared;

namespace DataAccess.Tests
{
    /// <summary>
    /// Shutting down and cancelling it turn from commands into System Actions, which have no
    /// branches, and the steps that turned the monitor off and on go.
    /// </summary>
    public sealed class ShutdownAsSystemActionMigrationTests : IDisposable
    {
        private const string BEFORE = "20261209215239_CommandsThroughPowerShell";
        private const string AFTER = "20261215084908_ShutdownAsSystemAction";

        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        [Fact]
        public void A_shutdown_becomes_a_system_action_and_its_seconds_its_delay()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int later = SavedCommand(flowId, null, 0, "Later", "SHUTDOWN_IN", " 90 ").Id;
            int atOnce = SavedCommand(flowId, null, 1, "At once", "SHUTDOWN_IN", "0").Id;
            int longest = SavedCommand(flowId, null, 2, "In 24 days", "SHUTDOWN_IN", "2147483").Id;
            int cancel = SavedCommand(flowId, null, 3, "Stay on", "CANCEL_SHUTDOWN", "30").Id;
            MigrateTo(AFTER);

            Read(later).ShouldBe(new Step(FlowStepTypeEnum.SYSTEM_ACTION, SystemActionTypeEnum.SHUTDOWN_IN, 90_000, ShellCommandModeEnum.CUSTOM, ""));
            Read(atOnce).ShouldBe(new Step(FlowStepTypeEnum.SYSTEM_ACTION, SystemActionTypeEnum.SHUTDOWN_IN, 0, ShellCommandModeEnum.CUSTOM, ""));
            Read(longest).ShouldBe(new Step(FlowStepTypeEnum.SYSTEM_ACTION, SystemActionTypeEnum.SHUTDOWN_IN, 2_147_483_000, ShellCommandModeEnum.CUSTOM, ""));
            Read(cancel).ShouldBe(new Step(FlowStepTypeEnum.SYSTEM_ACTION, SystemActionTypeEnum.CANCEL_SHUTDOWN, 0, ShellCommandModeEnum.CUSTOM, ""));
        }

        [Theory]
        [InlineData("{{Seconds}}", "shutdown /s /t {{Seconds}}")]
        [InlineData(" 6{{Zeros}} ", "shutdown /s /t 6{{Zeros}}")]
        [InlineData("-5", "shutdown /s /t -5")]
        [InlineData("1.5", "shutdown /s /t 1.5")]
        [InlineData("2147484", "shutdown /s /t 2147484")]
        [InlineData("99999999999999999999", "shutdown /s /t 99999999999999999999")]
        [InlineData("", "")]
        [InlineData("   ", "")]
        public void Seconds_that_are_no_delay_stay_a_command_with_its_branches(string seconds, string command)
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            Command shutdown = SavedCommand(flowId, null, 0, "Shut down", "SHUTDOWN_IN", seconds);
            SavedStep(flowId, shutdown.SuccessId, 0, "NOTIFY", "Good night");
            SavedStep(flowId, shutdown.FailureId, 0, "NOTIFY", "Still on");
            MigrateTo(AFTER);

            Read(shutdown.Id).ShouldBe(new Step(FlowStepTypeEnum.SYSTEM_COMMAND, SystemActionTypeEnum.LOCK_WORKSTATION, 0, ShellCommandModeEnum.CUSTOM, command));
            Outline(flowId).ShouldBe(
            [
                "0 Shut down",
                "  0 Success",
                "    0 Good night",
                "  1 Failure",
                "    0 Still on",
            ]);
        }

        [Fact]
        public void What_its_Success_held_comes_out_right_after_it_and_what_its_Failure_held_goes()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            SavedStep(flowId, null, 0, "WAIT", "Before");
            Command shutdown = SavedCommand(flowId, null, 1, "Shut down", "SHUTDOWN_IN", "60");
            SavedStep(flowId, null, 2, "WAIT", "After");
            SavedStep(flowId, shutdown.SuccessId, 1, "WAIT", "Second");
            int first = SavedStep(flowId, shutdown.SuccessId, 0, "LOOP", "First");
            SavedStep(flowId, first, 0, "WAIT", "Inside the first");
            int failed = SavedStep(flowId, shutdown.FailureId, 0, "LOOP", "Failed");
            SavedStep(flowId, failed, 0, "WAIT", "Inside the failed");
            MigrateTo(AFTER);

            Outline(flowId).ShouldBe(
            [
                "0 Before",
                "1 Shut down",
                "2 First",
                "  0 Inside the first",
                "3 Second",
                "4 After",
            ]);
            CountSteps().ShouldBe(6);
        }

        [Fact]
        public void One_inside_the_Success_of_another_comes_out_with_its_own_steps_after_it()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int loop = SavedStep(flowId, null, 0, "LOOP", "Every evening");
            Command outer = SavedCommand(flowId, loop, 0, "Outer", "SHUTDOWN_IN", "60");
            SavedStep(flowId, loop, 1, "WAIT", "After the outer");
            SavedStep(flowId, outer.SuccessId, 0, "WAIT", "Before the inner");
            Command inner = SavedCommand(flowId, outer.SuccessId, 1, "Inner", "CANCEL_SHUTDOWN", "");
            SavedStep(flowId, outer.SuccessId, 2, "WAIT", "After the inner");
            SavedStep(flowId, inner.SuccessId, 0, "WAIT", "In the inner");
            Command lost = SavedCommand(flowId, outer.FailureId, 0, "Lost", "SHUTDOWN_IN", "5");
            SavedStep(flowId, lost.SuccessId, 0, "WAIT", "In the lost");
            MigrateTo(AFTER);

            Outline(flowId).ShouldBe(
            [
                "0 Every evening",
                "  0 Outer",
                "  1 Before the inner",
                "  2 Inner",
                "  3 In the inner",
                "  4 After the inner",
                "  5 After the outer",
            ]);
            CountSteps().ShouldBe(7);
        }

        // The steps beside it have an order of their own in every flow and under every step.
        [Fact]
        public void Steps_in_another_flow_or_under_another_step_stay_where_they_are()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int otherId = SavedFlow();
            Command shutdown = SavedCommand(flowId, null, 4, "Shut down", "SHUTDOWN_IN", "60");
            SavedStep(flowId, shutdown.SuccessId, 0, "WAIT", "Moved");
            int loop = SavedStep(flowId, null, 7, "LOOP", "Loop");
            SavedStep(flowId, loop, 3, "WAIT", "Inside the loop");
            SavedStep(otherId, null, 5, "WAIT", "In the other flow");
            MigrateTo(AFTER);

            Outline(flowId).ShouldBe(["0 Shut down", "1 Moved", "2 Loop", "  3 Inside the loop"]);
            Outline(otherId).ShouldBe(["5 In the other flow"]);
        }

        // They were skipped with it. A section can't be disabled, and executes nothing anyway.
        [Fact]
        public void What_a_disabled_shutdown_held_comes_out_disabled()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            Command shutdown = SavedCommand(flowId, null, 0, "Shut down", "SHUTDOWN_IN", "60", isDisabled: true);
            int held = SavedStep(flowId, shutdown.SuccessId, 0, "WAIT", "Held");
            int section = SavedStep(flowId, shutdown.SuccessId, 1, "STAGE_MARKER", "Section");
            Command inner = SavedCommand(flowId, shutdown.SuccessId, 2, "Inner", "CANCEL_SHUTDOWN", "");
            int innerHeld = SavedStep(flowId, inner.SuccessId, 0, "WAIT", "Held by the inner");
            int beside = SavedStep(flowId, null, 1, "WAIT", "Beside");
            Command enabled = SavedCommand(flowId, null, 2, "Cancel", "CANCEL_SHUTDOWN", "");
            int enabledHeld = SavedStep(flowId, enabled.SuccessId, 0, "WAIT", "Held by the enabled");
            int disabledHeld = SavedStep(flowId, enabled.SuccessId, 1, "WAIT", "Disabled already", isDisabled: true);
            MigrateTo(AFTER);

            DisabledOf(flowId).ShouldBe([shutdown.Id, held, inner.Id, innerHeld, disabledHeld], ignoreOrder: true);
            DisabledOf(flowId).ShouldNotContain(section);
            DisabledOf(flowId).ShouldNotContain(beside);
            DisabledOf(flowId).ShouldNotContain(enabledHeld);
        }

        [Fact]
        public void A_reference_to_a_shutdown_is_cleared_and_every_other_stays()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            Command shutdown = SavedCommand(flowId, null, 0, "Shut down", "SHUTDOWN_IN", "60");
            Command command = SavedCommand(flowId, null, 1, "Say hello", "CUSTOM", "echo hello");
            int readsShutdown = SavedStep(flowId, shutdown.SuccessId, 0, "CHECK_VALUE", "Read the shutdown", referenceId: shutdown.Id);
            int readsCommand = SavedStep(flowId, command.SuccessId, 0, "CHECK_VALUE", "Read the command", referenceId: command.Id);
            MigrateTo(AFTER);

            ReferenceOf(readsShutdown).ShouldBeNull();
            ReferenceOf(readsCommand).ShouldBe(command.Id);
        }

        [Fact]
        public void The_steps_that_turned_the_monitor_off_and_on_go()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int sleep = SavedStep(flowId, null, 0, "SYSTEM_ACTION", "Sleep PC", action: "SLEEP_PC");
            SavedStep(flowId, null, 1, "SYSTEM_ACTION", "Monitor off", action: "MONITOR_OFF");
            SavedStep(flowId, null, 2, "SYSTEM_ACTION", "Monitor on", action: "MONITOR_ON");
            int locked = SavedStep(flowId, null, 3, "SYSTEM_ACTION", "Lock workstation", action: "LOCK_WORKSTATION");
            MigrateTo(AFTER);

            Outline(flowId).ShouldBe(["0 Sleep PC", "3 Lock workstation"]);
            Read(sleep).SystemAction.ShouldBe(SystemActionTypeEnum.SLEEP_PC);
            Read(locked).SystemAction.ShouldBe(SystemActionTypeEnum.LOCK_WORKSTATION);
        }

        // Every step has both columns, and one word the enums no longer have would fail the whole flow's load.
        [Fact]
        public void A_step_of_another_type_takes_words_that_still_exist_and_keeps_the_rest()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int wait = SavedStep(flowId, null, 0, "WAIT", "Wait", mode: "SHUTDOWN_IN", value: "90", action: "MONITOR_OFF");
            int sleep = SavedStep(flowId, null, 1, "SYSTEM_ACTION", "Sleep PC", mode: "CANCEL_SHUTDOWN", action: "SLEEP_PC");
            int kill = SavedCommand(flowId, null, 2, "Close it", "KILL_PROCESS", "notepad", action: "MONITOR_ON").Id;
            MigrateTo(AFTER);

            Read(wait).ShouldBe(new Step(FlowStepTypeEnum.WAIT, SystemActionTypeEnum.LOCK_WORKSTATION, 0, ShellCommandModeEnum.CUSTOM, "90"));
            Read(sleep).ShouldBe(new Step(FlowStepTypeEnum.SYSTEM_ACTION, SystemActionTypeEnum.SLEEP_PC, 0, ShellCommandModeEnum.CUSTOM, ""));
            Read(kill).ShouldBe(new Step(FlowStepTypeEnum.SYSTEM_COMMAND, SystemActionTypeEnum.LOCK_WORKSTATION, 0, ShellCommandModeEnum.KILL_PROCESS, "notepad"));
        }

        [Fact]
        public void Going_back_makes_them_commands_again()
        {
            MigrateTo(BEFORE);
            int flowId = SavedFlow();
            int shutdown = SavedCommand(flowId, null, 0, "Shut down", "SHUTDOWN_IN", "90").Id;
            int cancel = SavedCommand(flowId, null, 1, "Cancel", "CANCEL_SHUTDOWN", "").Id;
            int sleep = SavedStep(flowId, null, 2, "SYSTEM_ACTION", "Sleep PC", action: "SLEEP_PC");
            MigrateTo(AFTER);
            MigrateTo(BEFORE);

            ReadWords(shutdown).ShouldBe("SYSTEM_COMMAND, SHUTDOWN_IN, 90, LOCK_WORKSTATION, 0");
            ReadWords(cancel).ShouldBe("SYSTEM_COMMAND, CANCEL_SHUTDOWN, , LOCK_WORKSTATION, 0");
            ReadWords(sleep).ShouldBe("SYSTEM_ACTION, CUSTOM, , SLEEP_PC, 0");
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

            return OldRows.Flow(db, "Evening");
        }

        private Command SavedCommand(int flowId, int? parentId, int orderNumber, string name, string mode, string value,
            string action = "LOCK_WORKSTATION", bool isDisabled = false)
        {
            int id = SavedStep(flowId, parentId, orderNumber, "SYSTEM_COMMAND", name, mode, value, action, null, isDisabled);

            return new Command(
                id,
                SavedStep(flowId, id, 0, "SUCCESS", "Success"),
                SavedStep(flowId, id, 1, "FAILURE", "Failure"));
        }

        private int SavedStep(int flowId, int? parentId, int orderNumber, string type, string name,
            string mode = "CUSTOM", string value = "", string action = "LOCK_WORKSTATION", int? referenceId = null, bool isDisabled = false)
        {
            using AppDbContext db = _database.CreateDbContext();

            return OldRows.StepWithoutShell(db, flowId, parentId, type, name, orderNumber, mode, value, action, referenceId, isDisabled);
        }

        private Step Read(int id)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowSteps
                .Where(x => x.Id == id)
                .Select(x => new Step(x.FlowStepType, x.SystemActionType, x.WaitForMilliseconds, x.ShellCommandMode, x.ShellCommandValue))
                .Single();
        }

        private string ReadWords(int id)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.Database
                .SqlQueryRaw<string>(@"
                    SELECT FlowStepType || ', ' || ShellCommandMode || ', ' || ShellCommandValue || ', ' || SystemActionType || ', ' || WaitForMilliseconds AS Value
                    FROM FlowSteps WHERE Id = {0}", id)
                .AsEnumerable()
                .Single();
        }

        private int? ReferenceOf(int id)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowSteps.Where(x => x.Id == id).Select(x => x.FlowStepReferenceId).Single();
        }

        private List<int> DisabledOf(int flowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowSteps.Where(x => x.RootId == flowId && x.IsDisabled).Select(x => x.Id).ToList();
        }

        private int CountSteps()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowSteps.Count();
        }

        // Each step as its order number and name, indented under its parent.
        private List<string> Outline(int flowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            List<FlowStep> steps = db.FlowSteps
                .Where(x => x.RootId == flowId)
                .OrderBy(x => x.OrderNumber)
                .Select(x => new FlowStep { Id = x.Id, FlowId = x.FlowId, ParentFlowStepId = x.ParentFlowStepId, OrderNumber = x.OrderNumber, Name = x.Name })
                .ToList();

            List<string> lines = [];
            AddLines(lines, steps, null, flowId, 0);

            return lines;
        }

        // Only a step at the top says which flow it is in.
        private static void AddLines(List<string> lines, List<FlowStep> steps, int? parentId, int? flowId, int depth)
        {
            foreach (FlowStep step in steps.Where(x => x.ParentFlowStepId == parentId && x.FlowId == flowId))
            {
                lines.Add($"{new string(' ', depth * 2)}{step.OrderNumber} {step.Name}");
                AddLines(lines, steps, step.Id, null, depth + 1);
            }
        }

        private sealed record Command(int Id, int SuccessId, int FailureId);

        private sealed record Step(FlowStepTypeEnum Type, SystemActionTypeEnum SystemAction, int WaitForMilliseconds, ShellCommandModeEnum ShellMode, string ShellValue);
    }
}
