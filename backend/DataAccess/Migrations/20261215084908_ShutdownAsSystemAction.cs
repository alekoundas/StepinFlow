using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess.Migrations
{
    /// <summary>
    /// Shutting down and calling it off are System Actions now, not commands, and have no branches:
    /// the steps under such a command's Success come out right after it and those under its Failure
    /// go. Turning the monitor off and on is gone, and its steps with it.
    /// </summary>
    public partial class ShutdownAsSystemAction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The delay is a number, at most 24.8 days. Seconds that are more, or a {{variable}}, stay
            // a command, the one it executed, branches and all. With none at all it is an empty
            // command, which an execution refuses as it did before.
            migrationBuilder.Sql(@"
                UPDATE FlowSteps SET
                    ShellCommandMode = 'CUSTOM',
                    ShellCommandValue = 'shutdown /s /t ' || trim(ShellCommandValue)
                WHERE FlowStepType = 'SYSTEM_COMMAND' AND ShellCommandMode = 'SHUTDOWN_IN' AND trim(ShellCommandValue) <> ''
                  AND (trim(ShellCommandValue) GLOB '*[^0-9]*' OR CAST(trim(ShellCommandValue) AS INTEGER) > 2147483);

                UPDATE FlowSteps SET ShellCommandMode = 'CUSTOM', ShellCommandValue = ''
                WHERE FlowStepType = 'SYSTEM_COMMAND' AND ShellCommandMode = 'SHUTDOWN_IN' AND trim(ShellCommandValue) = '';");

            migrationBuilder.Sql(@"
                CREATE TEMP TABLE Shutdowns AS
                SELECT Id FROM FlowSteps
                WHERE FlowStepType = 'SYSTEM_COMMAND' AND ShellCommandMode IN ('SHUTDOWN_IN', 'CANCEL_SHUTDOWN');

                DELETE FROM FlowSteps
                WHERE FlowStepType = 'FAILURE' AND ParentFlowStepId IN (SELECT Id FROM Shutdowns);");

            // Every step beside a shutdown, in its order, and after each shutdown the steps under its
            // Success, which can be shutdowns themselves. Place sorts a step before the ones that come
            // out of it. What a disabled shutdown held was skipped with it, so it comes out disabled.
            migrationBuilder.Sql(@"
                CREATE TEMP TABLE Placed AS
                WITH RECURSIVE Walk (Id, ParentFlowStepId, FlowId, IsDisabled, Place) AS (
                    SELECT step.Id, step.ParentFlowStepId, step.FlowId, step.IsDisabled, printf('%010d/%010d', step.OrderNumber, step.Id)
                    FROM FlowSteps step
                    WHERE EXISTS (
                            SELECT 1 FROM Shutdowns JOIN FlowSteps shutdown ON shutdown.Id = Shutdowns.Id
                            WHERE shutdown.ParentFlowStepId IS step.ParentFlowStepId AND shutdown.FlowId IS step.FlowId)
                      AND NOT EXISTS (
                            SELECT 1 FROM FlowSteps branch
                            WHERE branch.Id = step.ParentFlowStepId AND branch.ParentFlowStepId IN (SELECT Id FROM Shutdowns))
                    UNION ALL
                    SELECT child.Id, Walk.ParentFlowStepId, Walk.FlowId,
                        child.IsDisabled OR (Walk.IsDisabled AND child.FlowStepType <> 'STAGE_MARKER'),
                        Walk.Place || printf('/%010d/%010d', child.OrderNumber, child.Id)
                    FROM Walk
                    JOIN FlowSteps success ON success.ParentFlowStepId = Walk.Id
                    JOIN FlowSteps child ON child.ParentFlowStepId = success.Id
                    WHERE Walk.Id IN (SELECT Id FROM Shutdowns)
                )
                SELECT Id, ParentFlowStepId, FlowId, IsDisabled,
                    ROW_NUMBER() OVER (PARTITION BY ParentFlowStepId, FlowId ORDER BY Place) - 1 AS OrderNumber
                FROM Walk;

                UPDATE FlowSteps SET
                    ParentFlowStepId = Placed.ParentFlowStepId,
                    FlowId = Placed.FlowId,
                    IsDisabled = Placed.IsDisabled,
                    OrderNumber = Placed.OrderNumber
                FROM Placed
                WHERE Placed.Id = FlowSteps.Id;

                DELETE FROM FlowSteps
                WHERE FlowStepType = 'SUCCESS' AND ParentFlowStepId IN (SELECT Id FROM Shutdowns);");

            // Nothing reads the result of a System Action or breaks out of one.
            migrationBuilder.Sql(@"
                UPDATE FlowSteps SET FlowStepReferenceId = NULL
                WHERE FlowStepReferenceId IN (SELECT Id FROM Shutdowns);

                UPDATE FlowSteps SET
                    FlowStepType = 'SYSTEM_ACTION',
                    SystemActionType = ShellCommandMode,
                    WaitForMilliseconds = CASE ShellCommandMode WHEN 'SHUTDOWN_IN' THEN CAST(trim(ShellCommandValue) AS INTEGER) * 1000 ELSE 0 END,
                    ShellCommandMode = 'CUSTOM',
                    ShellCommandValue = '',
                    ShellWorkingDirectory = '',
                    ShellArguments = '',
                    ShellSuccessExitCodes = '0',
                    ShellResultSource = 'STDOUT',
                    ResultExtractPattern = '',
                    TimeoutMilliseconds = 0
                WHERE Id IN (SELECT Id FROM Shutdowns);

                DROP TABLE Placed;
                DROP TABLE Shutdowns;");

            // A step of another type still holding one of the words takes one that exists.
            migrationBuilder.Sql(@"
                DELETE FROM FlowSteps
                WHERE FlowStepType = 'SYSTEM_ACTION' AND SystemActionType IN ('MONITOR_OFF', 'MONITOR_ON');

                UPDATE FlowSteps SET SystemActionType = 'LOCK_WORKSTATION'
                WHERE SystemActionType IN ('MONITOR_OFF', 'MONITOR_ON');

                UPDATE FlowSteps SET ShellCommandMode = 'CUSTOM'
                WHERE ShellCommandMode IN ('SHUTDOWN_IN', 'CANCEL_SHUTDOWN');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Commands again, without the branches they had: those steps stay where they are.
            migrationBuilder.Sql(@"
                UPDATE FlowSteps SET
                    FlowStepType = 'SYSTEM_COMMAND',
                    ShellCommandMode = SystemActionType,
                    ShellCommandValue = CASE SystemActionType WHEN 'SHUTDOWN_IN' THEN CAST((WaitForMilliseconds + 999) / 1000 AS TEXT) ELSE '' END,
                    SystemActionType = 'LOCK_WORKSTATION',
                    WaitForMilliseconds = 0
                WHERE FlowStepType = 'SYSTEM_ACTION' AND SystemActionType IN ('SHUTDOWN_IN', 'CANCEL_SHUTDOWN');

                UPDATE FlowSteps SET SystemActionType = 'LOCK_WORKSTATION'
                WHERE SystemActionType IN ('SHUTDOWN_IN', 'CANCEL_SHUTDOWN');");
        }
    }
}
