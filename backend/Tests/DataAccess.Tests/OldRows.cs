using Microsoft.EntityFrameworkCore;

namespace DataAccess.Tests
{
    /// <summary>
    /// Rows written as SQL, for a migration test whose tables are older than the model: EF would
    /// write every column the model has, and the table does not have them yet. Only the id is read
    /// back, which every version of a table has.
    /// </summary>
    internal static class OldRows
    {
        /// <summary>A flow as every table since the hidden ones has it, before the deleted mark.</summary>
        public static int Flow(AppDbContext db, string name, bool isSubFlow = false)
        {
            db.Database.ExecuteSqlRaw(@"
                INSERT INTO Flows (Name, Description, IsSubFlow, IsQaTest, IsHidden, PublicId, CreatedOn)
                VALUES ({0}, '', {1}, 0, 0, {2}, '2026-11-01');", name, isSubFlow, Guid.NewGuid().ToString().ToUpperInvariant());

            return db.Flows.Max(x => x.Id);
        }

        public static int Area(AppDbContext db, int flowId, string name)
        {
            db.Database.ExecuteSqlRaw(@"
                INSERT INTO FlowAreas (Name, Type, SizingMode, LocationX, LocationY, Width, Height, RatioX, RatioY, RatioWidth, RatioHeight,
                    ProcessName, TitlePattern, TitleMatchMode, UseClientArea, TabMatchValue, TabMatchOn, MonitorDeviceName, FlowId,
                    CreatedOn, UpdatedOn, AuthoredDpi, IsMain)
                VALUES ({0}, 'APPLICATION', 'ABSOLUTE_PX', 0, 0, 0, 0, 0, 0, 0, 0,
                    'app', '', 'CONTAINS', 1, '', 'URL', '', {1},
                    '2026-11-01', '2026-11-01', 0, 0);", name, flowId);

            return db.FlowAreas.Max(x => x.Id);
        }

        /// <summary>An area from when a tab was found by its address and a window could be started, up to the borders' rename.</summary>
        public static int AreaWithAddress(AppDbContext db, int flowId, string name, bool useClientArea = true)
        {
            db.Database.ExecuteSqlRaw(@"
                INSERT INTO FlowAreas (Name, Type, SizingMode, LocationX, LocationY, Width, Height, RatioX, RatioY, RatioWidth, RatioHeight,
                    ProcessName, TitlePattern, TitleMatchMode, UseClientArea, TabAddress, MonitorDeviceName, FlowId,
                    CreatedOn, UpdatedOn, AuthoredDpi, IsMain, LaunchCommand)
                VALUES ({0}, 'APPLICATION', 'ABSOLUTE_PX', 0, 0, 0, 0, 0, 0, 0, 0,
                    'app', '', 'CONTAINS', {1}, '', '', {2},
                    '2026-11-07', '2026-11-07', 0, 0, '');", name, useClientArea, flowId);

            return db.FlowAreas.Max(x => x.Id);
        }

        /// <summary>An area from the borders' rename up to a game's aspect ratio.</summary>
        public static int AreaWithBorders(AppDbContext db, int flowId, string name, string type, bool ignoreWindowBorders = true, string? scalesWith = null,
            int? parentFlowAreaId = null, string sizingMode = "ABSOLUTE_PX", float ratioWidth = 0f, float ratioHeight = 0f, int width = 0, int height = 0)
        {
            db.Database.ExecuteSqlRaw(@"
                INSERT INTO FlowAreas (Name, Type, IsMain, ScalesWith, AuthoredDpi, ParentFlowAreaId, SizingMode, LocationX, LocationY, Width, Height,
                    RatioX, RatioY, RatioWidth, RatioHeight, ProcessName, TitlePattern, TitleMatchMode, IgnoreWindowBorders, LaunchCommand, TabAddress,
                    MonitorDeviceName, FlowId, CreatedOn, UpdatedOn)
                VALUES ({0}, {1}, 0, {2}, 120, {3}, {4}, 0, 0, {5}, {6},
                    0, 0, {7}, {8}, {0}, '', 'CONTAINS', {9}, '', '',
                    '', {10}, '2026-12-01', '2026-12-01');",
                name, type, scalesWith!, parentFlowAreaId, sizingMode, width, height, ratioWidth, ratioHeight, ignoreWindowBorders, flowId);

            return db.FlowAreas.Max(x => x.Id);
        }

        /// <summary>A step at the top of the flow when it has no parent, under its parent when it has one.</summary>
        public static int Step(AppDbContext db, int flowId, int? parentFlowStepId, string flowStepType, string name, int orderNumber,
            int? flowAreaId = null, string runCommandPreset = "CUSTOM", string runCommandValue = "", int? subFlowId = null, bool endExecutionAsSuccess = false)
        {
            int? topLevelFlowId = null;
            if (parentFlowStepId == null)
                topLevelFlowId = flowId;

            // None has a default once a later migration rebuilds the table, as dropping a column does,
            // so each is written once the table has it.
            string laterColumns = "";
            string laterValues = "";
            foreach ((string column, string value) in new[] { ("LaunchArguments", "''"), ("IsCloseForced", "0"), ("IsDisabled", "0") })
            {
                if (!HasColumn(db, "FlowSteps", column))
                    continue;

                laterColumns += ", " + column;
                laterValues += ", " + value;
            }

            // Only the constant columns above are joined in; every value is a parameter.
#pragma warning disable EF1003
            db.Database.ExecuteSqlRaw(@"
                INSERT INTO FlowSteps (FlowId, RootId, ParentFlowStepId, FlowAreaId, FlowStepType, Name, OrderNumber, RunCommandPreset, RunCommandValue,
                    SubFlowId, EndExecutionAsSuccess,
                    CodeComment, ConditionText, ConditionTextEnd, CreatedOn, IsLoopInfinite, KeyboardInputText,
                    LoopCount, MaxMatches, Message, OcrLanguage, PollIntervalMilliseconds, ResultExtractPattern, ResultSource,
                    RunCommandShell, RunCommandWorkingDirectory, SearchMode, SuccessExitCodes, SystemActionType, TemplateMatchMode,
                    TimeoutMilliseconds, WaitForMilliseconds, WaitForMillisecondsMax, WindowHeight, WindowWidth" + laterColumns + @")
                VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8},
                    {9}, {10},
                    '', '', '', '2026-11-01', 0, '',
                    0, 0, '', '', 0, '', 'STDOUT',
                    'CMD', '', 'FIND_BEST', '0', 'LOCK_WORKSTATION', 'SHAPE',
                    0, 0, 0, 0, 0" + laterValues + ");",
                topLevelFlowId, flowId, parentFlowStepId, flowAreaId, flowStepType, name, orderNumber, runCommandPreset, runCommandValue,
                subFlowId, endExecutionAsSuccess);
#pragma warning restore EF1003

            return db.FlowSteps.Max(x => x.Id);
        }

        /// <summary>A step at the top of the flow from the Shell rename up to the drop of a command's shell.</summary>
        public static int StepWithShell(AppDbContext db, int flowId, string flowStepType, int orderNumber, string shellCommandMode, string shellType, string shellCommandValue)
        {
            db.Database.ExecuteSqlRaw(@"
                INSERT INTO FlowSteps (FlowId, RootId, FlowStepType, Name, OrderNumber, ShellCommandMode, ShellType, ShellCommandValue,
                    CodeComment, ConditionText, ConditionTextEnd, CreatedOn, EndExecutionAsSuccess, IsLoopInfinite, KeyboardInputText,
                    LoopCount, MaxMatches, Message, OcrLanguage, PollIntervalMilliseconds, ResultExtractPattern, ShellResultSource,
                    ShellWorkingDirectory, SearchMode, ShellSuccessExitCodes, SystemActionType, TemplateMatchMode,
                    TimeoutMilliseconds, WaitForMilliseconds, WaitForMillisecondsMax, WindowHeight, WindowWidth, ShellArguments, IsCloseForced, IsDisabled)
                VALUES ({0}, {0}, {1}, {2}, {3}, {4}, {5}, {6},
                    '', '', '', '2026-12-05', 0, 0, '',
                    0, 0, '', '', 0, '', 'STDOUT',
                    '', 'FIND_BEST', '0', 'LOCK_WORKSTATION', 'SHAPE',
                    0, 0, 0, 0, 0, '', 0, 0);",
                flowId, flowStepType, $"Step {orderNumber}", orderNumber, shellCommandMode, shellType, shellCommandValue);

            return db.FlowSteps.Max(x => x.Id);
        }

        /// <summary>
        /// A step since the drop of a command's shell, at the top of the flow when it has no parent.
        /// Its words are text, so they can be ones the enums no longer have.
        /// </summary>
        public static int StepWithoutShell(AppDbContext db, int flowId, int? parentFlowStepId, string flowStepType, string name, int orderNumber,
            string shellCommandMode, string shellCommandValue, string systemActionType, int? flowStepReferenceId, bool isDisabled)
        {
            int? topLevelFlowId = null;
            if (parentFlowStepId == null)
                topLevelFlowId = flowId;

            db.Database.ExecuteSqlRaw(@"
                INSERT INTO FlowSteps (FlowId, RootId, ParentFlowStepId, FlowStepType, Name, OrderNumber, ShellCommandMode, ShellCommandValue,
                    SystemActionType, FlowStepReferenceId, IsDisabled,
                    CodeComment, ConditionText, ConditionTextEnd, CreatedOn, EndExecutionAsSuccess, IsLoopInfinite, KeyboardInputText,
                    LoopCount, MaxMatches, Message, OcrLanguage, PollIntervalMilliseconds, ResultExtractPattern, ShellResultSource,
                    ShellWorkingDirectory, SearchMode, ShellSuccessExitCodes, TemplateMatchMode,
                    TimeoutMilliseconds, WaitForMilliseconds, WaitForMillisecondsMax, WindowHeight, WindowWidth, ShellArguments, IsCloseForced)
                VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7},
                    {8}, {9}, {10},
                    '', '', '', '2026-12-12', 0, 0, '',
                    0, 0, '', '', 0, '', 'STDOUT',
                    '', 'FIND_BEST', '0', 'SHAPE',
                    0, 0, 0, 0, 0, '', 0);",
                topLevelFlowId!, flowId, parentFlowStepId!, flowStepType, name, orderNumber, shellCommandMode, shellCommandValue,
                systemActionType, flowStepReferenceId!, isDisabled);

            return db.FlowSteps.Max(x => x.Id);
        }

        private static bool HasColumn(AppDbContext db, string table, string column)
        {
            return db.Database
                .SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM pragma_table_info({0}) WHERE name = {1}", table, column)
                .AsEnumerable()
                .Single() > 0;
        }
    }
}
