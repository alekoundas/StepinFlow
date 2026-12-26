using Business.Engine;
using Business.Engine.Debugging;
using Business.Flows.FlowValidationService;
using Core.Enums;
using Core.Helpers;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Ports;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// Starts an execution, unless a permission is missing, or the flow or a sub-flow it calls has a
    /// validation error. Refused here, with the reason, before the engine is asked - the engine
    /// executes whatever it is given.
    /// </summary>
    internal class StartExecutionHandler
    {
        private readonly IExecutionEngine _executionEngine;
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly IFlowValidationService _flowValidationService;
        private readonly IDebuggerHotkeyService _debuggerHotkeyService;
        private readonly ISystemPermissionService _systemPermissionService;

        public StartExecutionHandler(IExecutionEngine executionEngine, IDbContextFactory<AppDbContext> dbContextFactory, IFlowValidationService flowValidationService, IDebuggerHotkeyService debuggerHotkeyService, ISystemPermissionService systemPermissionService)
        {
            _executionEngine = executionEngine;
            _dbContextFactory = dbContextFactory;
            _flowValidationService = flowValidationService;
            _debuggerHotkeyService = debuggerHotkeyService;
            _systemPermissionService = systemPermissionService;
        }

        public async Task<ResultDto<int>> HandleAsync(ExecutionStartDto dto, CancellationToken ct)
        {
            SystemPermissionStatusDto permissions = _systemPermissionService.GetStatus();
            if (permissions.Desktop.State != PermissionStateEnum.GRANTED)
                return ResultDto<int>.Failure("Desktop control is off, so a flow cannot see the screen or press keys. Allow it from Home.");

            if (permissions.Input.State != PermissionStateEnum.GRANTED)
                return ResultDto<int>.Failure("Input monitoring is off, so no hotkey could pause or stop a flow. Allow it from Home.");

            if (permissions.BrowserTabs != null && permissions.BrowserTabs.State != PermissionStateEnum.GRANTED)
                return ResultDto<int>.Failure("Browser tabs are off, so a flow cannot read a browser's tabs. Allow them from Home.");

            string? refusal = await RefusalAsync(dto.FlowId, ct);
            if (refusal != null)
                return ResultDto<int>.Failure(refusal);

            // The keys as Settings has them now, the ones the page shows on its buttons.
            await _debuggerHotkeyService.BindAsync(ct);

            try
            {
                // Not the request's token: the execution outlives the call that asked for it.
                int executionId = await _executionEngine.StartAsync(dto, CancellationToken.None);

                // Not awaited: it listens for as long as the execution goes on.
                _ = _debuggerHotkeyService.ListenUntilAsync(_executionEngine.Completion);

                return ResultDto<int>.Success(executionId);
            }
            catch (InvalidOperationException ex)
            {
                return ResultDto<int>.Failure(ex.Message);
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The flow and every sub-flow it calls: a sub-flow with errors breaks the execution as surely.
        private async Task<string?> RefusalAsync(int flowId, CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            // Its steps stay until the cleanup on Home.
            if (!await dbContext.Flows.AnyAsync(x => x.Id == flowId && !x.IsDeleted, ct))
                return "That flow is not there any more.";

            HashSet<int> validated = new HashSet<int>();
            Queue<int> pending = new Queue<int>();
            pending.Enqueue(flowId);

            while (pending.Count > 0)
            {
                int id = pending.Dequeue();
                if (!validated.Add(id))
                    continue;

                FlowValidationResultDto validation = await _flowValidationService.ValidateAsync(dbContext, id, ct);
                if (validation.HasErrors)
                    return await MessageAsync(dbContext, id, validation, ct);

                List<FlowStep> steps = await dbContext.FlowSteps
                    .AsNoTracking()
                    .Where(x => x.RootId == id)
                    .Select(x => new FlowStep { Id = x.Id, ParentFlowStepId = x.ParentFlowStepId, IsDisabled = x.IsDisabled, SubFlowId = x.SubFlowId })
                    .ToListAsync(ct);

                // A disabled step's sub-flow is not executed, so what is wrong with it stops nothing.
                foreach (FlowStep step in TreeStepHelper.WithoutDisabled(steps).Where(x => x.SubFlowId != null))
                    pending.Enqueue(step.SubFlowId!.Value);
            }

            return null;
        }

        // Which flow, which step and the first thing wrong with it.
        private static async Task<string> MessageAsync(AppDbContext dbContext, int flowId, FlowValidationResultDto validation, CancellationToken ct)
        {
            string name = await dbContext.Flows.Where(x => x.Id == flowId).Select(x => x.Name).FirstOrDefaultAsync(ct) ?? "This flow";
            FlowValidationIssueDto first = validation.Issues.First(x => x.Severity == ValidationSeverityEnum.ERROR);

            string where = string.Empty;
            if (!string.IsNullOrWhiteSpace(first.FlowStepName))
                where = $" \"{first.FlowStepName}\":";

            return $"\"{name}\" has errors to fix before it can execute.{where} {first.Message}";
        }
    }
}
