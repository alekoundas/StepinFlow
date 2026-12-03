using Business.FlowScript.Diagnostics;
using Business.FlowScript.Models;
using Business.Flows.FlowValidationService;
using Business.Repository;
using Core.Enums;
using Core.Helpers;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Business.Flows.DataService.DataHandlers
{
    /// <summary>
    /// Every change to a flow as a whole: the flow row, its inputs, and the writes that
    /// span all of its tables - an import, a clone, an extraction into a sub-flow.
    /// </summary>
    public sealed class FlowDataService : BaseDataService
    {
        private readonly FlowChangeQueue _flowChangeQueue;

        public FlowDataService(
            IDbContextFactory<AppDbContext> dbContextFactory,
            IFlowValidationService flowValidationService,
            FlowChangeQueue flowChangeQueue) : base(dbContextFactory, flowValidationService)
        {
            _flowChangeQueue = flowChangeQueue;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public async Task<ResultDto<int>> CreateAsync(Flow flow, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);

            string? taken = await ValidateNameIsFreeAsync(dbContext, flow.Name, 0, ct);
            if (taken != null)
                return ResultDto<int>.Failure(taken);

            // A new flow is a new identity. Only an import takes one from outside, through ReplaceAsync.
            flow.Id = 0;
            flow.PublicId = Guid.NewGuid();

            dbContext.Flows.Add(flow);
            await dbContext.SaveChangesAsync(ct);
            _flowChangeQueue.Changed(flow.Id);

            return ResultDto<int>.Success(flow.Id);
        }

        /// <summary>
        /// The recording setup's flow with its main area and the steps that ready its window -
        /// launching it, resizing it - before the first click, so the name is reserved. Saves
        /// twice, because the steps name the flow by id, so in a transaction.
        /// </summary>
        public async Task<ResultDto<int>> CreateForRecordingAsync(Flow flow, FlowArea mainArea, IReadOnlyList<FlowStep> steps, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);
            await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(ct);

            string? taken = await ValidateNameIsFreeAsync(dbContext, flow.Name, 0, ct);
            if (taken != null)
                return ResultDto<int>.Failure(taken);

            flow.Id = 0;
            mainArea.Id = 0;
            mainArea.IsMain = true;
            mainArea.Flow = flow;

            dbContext.Flows.Add(flow);
            dbContext.FlowAreas.Add(mainArea);
            await dbContext.SaveChangesAsync(ct);

            for (int i = 0; i < steps.Count; i++)
            {
                FlowStep step = steps[i];
                step.RootId = flow.Id;
                step.FlowId = flow.Id;
                step.OrderNumber = i;
                await FlowStepDataService.CreateAsync(dbContext, step, [], ct);
            }

            await transaction.CommitAsync(ct);
            _flowChangeQueue.Changed(flow.Id);

            return ResultDto<int>.Success(flow.Id);
        }

        /// <summary>
        /// A new flow with a copy of everything the flow has: its areas, points, inputs, templates
        /// and steps, linked to each other as the flow's are. A sub-flow or a Discord bot a step uses
        /// is not the flow's, so the copy uses the same one. Saves twice, because the steps name the
        /// flow by id, so in a transaction.
        /// </summary>
        public async Task<ResultDto<int>> CloneAsync(CloneFlowDto dto, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);
            await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(ct);

            // The row itself, untracked, so every setting comes along: only what makes it another flow changes.
            Flow? copy = await dbContext.Flows.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dto.FlowId && !x.IsDeleted, ct);
            if (copy == null)
                return ResultDto<int>.Failure("That flow no longer exists.");

            string? taken = await ValidateNameIsFreeAsync(dbContext, dto.Name, 0, ct);
            if (taken != null)
                return ResultDto<int>.Failure(taken);

            copy.Id = 0;
            copy.PublicId = Guid.NewGuid();
            copy.Name = dto.Name;
            copy.Description = dto.Description;
            copy.IsHidden = false;
            copy.UpdatedOn = null;

            dbContext.Flows.Add(copy);
            await dbContext.SaveChangesAsync(ct);

            Dictionary<int, FlowArea> areas = await CloneAreasAsync(dbContext, dto.FlowId, copy.Id, ct);
            Dictionary<int, FlowPoint> points = await ClonePointsAsync(dbContext, dto.FlowId, copy.Id, areas, ct);
            Dictionary<int, FlowTemplate> pictures = await CloneTemplatesAsync(dbContext, dto.FlowId, copy.Id, ct);
            await CloneInputsAsync(dbContext, dto.FlowId, copy.Id, ct);
            await CloneStepsAsync(dbContext, dto.FlowId, copy.Id, areas, points, pictures, ct);

            // One save for the whole graph: EF inserts in dependency order and fills every key from the links.
            await dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            _flowChangeQueue.Changed(copy.Id);

            return ResultDto<int>.Success(copy.Id);
        }

        /// <summary>
        /// Deletes a flow the recording setup created while it holds only what the setup wrote: no
        /// steps but the one that launches the application and the one that resizes it. Anything
        /// more is work, and the flow is kept. True when it was deleted.
        /// </summary>
        public async Task<ResultDto<bool>> DeleteRecordingSetupAsync(int id, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);

            List<FlowStep> steps = await dbContext.FlowSteps
                .AsNoTracking()
                .Where(x => x.RootId == id)
                .Where(x => x.FlowStepType != FlowStepTypeEnum.SUCCESS && x.FlowStepType != FlowStepTypeEnum.FAILURE)
                .ToListAsync(ct);

            int launches = steps.Count(x => x.ShellCommandMode == ShellCommandModeEnum.LAUNCH_APP);
            int resizes = steps.Count(x => x.FlowStepType == FlowStepTypeEnum.WINDOW_RESIZE);
            if (launches > 1 || resizes > 1 || launches + resizes != steps.Count)
                return ResultDto<bool>.Success(false);

            await dbContext.Flows.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
            _flowChangeQueue.Changed(id);

            return ResultDto<bool>.Success(true);
        }

        /// <summary>
        /// The flow form: the flow's own fields. Areas, points and inputs have tabs of their own and
        /// are saved one at a time, so they are left as they are.
        /// </summary>
        public async Task<ResultDto<Flow>> UpdateAsync(FlowDto dto, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);

            Flow? flow = await dbContext.Flows.FirstOrDefaultAsync(x => x.Id == dto.Id, ct);

            if (flow == null)
                return ResultDto<Flow>.Failure("Flow not found");

            string? taken = await ValidateNameIsFreeAsync(dbContext, dto.Name, dto.Id, ct);
            if (taken != null)
                return ResultDto<Flow>.Failure(taken);

            flow.Name = dto.Name;
            flow.Description = dto.Description;

            await dbContext.SaveChangesAsync(ct);
            _flowChangeQueue.Changed(flow.Id);

            return ResultDto<Flow>.Success(flow);
        }

        /// <summary>
        /// Deletes a flow with its executions. Its row reaches millions below it - every execution
        /// step that executed one of its steps - so it is hidden for good instead, at once, and the
        /// cleanup on Home takes the rows. Whether an execution is using it is the handler's to ask.
        /// </summary>
        public async Task<ResultDto<bool>> DeleteAsync(int id, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);
            await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(ct);

            int count = await dbContext.Flows
                .Where(x => x.Id == id && !x.IsDeleted)
                .ExecuteUpdateAsync(x => x.SetProperty(flow => flow.IsDeleted, true).SetProperty(flow => flow.IsHidden, true), ct);

            if (count <= 0)
                return ResultDto<bool>.Failure("Entity doesnt exist in the Database!");

            await ExecutionDataService.DeleteWhereAsync(dbContext, x => x.FlowId == id, ct);

            // What deleting the row would have cleared: the callers' link to it.
            List<int> callerIds = await dbContext.FlowSteps.Where(x => x.SubFlowId == id).Select(x => x.RootId).Distinct().ToListAsync(ct);
            await dbContext.FlowSteps.Where(x => x.SubFlowId == id).ExecuteUpdateAsync(x => x.SetProperty(step => step.SubFlowId, (int?)null), ct);

            await transaction.CommitAsync(ct);

            _flowChangeQueue.Changed(id);
            foreach (int callerId in callerIds)
                _flowChangeQueue.Changed(callerId);

            return ResultDto<bool>.Success(true);
        }

        /// <summary>
        /// Points each Sub Flow step of a script at the sub-flow it names: by Id, else by name. A step
        /// whose flow is not here, or is not a sub-flow, is left without one and comes back as a
        /// warning naming it; nothing is made a sub-flow on the file's word.
        /// </summary>
        public async Task<List<Diagnostic>> LinkSubFlowsAsync(FlowScriptSchema schema, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);

            return await LinkSubFlowsAsync(dbContext, schema, ct);
        }

        /// <summary>The same, inside the caller's transaction, so a sub-flow it just imported is found.</summary>
        public static async Task<List<Diagnostic>> LinkSubFlowsAsync(AppDbContext dbContext, FlowScriptSchema schema, CancellationToken ct)
        {
            List<Diagnostic> warnings = new List<Diagnostic>();
            if (schema.SubFlows.Count == 0)
                return warnings;

            // A hidden flow is not on this branch, so nothing here can call it.
            List<Flow> flows = await dbContext.Flows
                .AsNoTracking()
                .Where(x => !x.IsHidden)
                .Select(x => new Flow { Id = x.Id, Name = x.Name, PublicId = x.PublicId, IsSubFlow = x.IsSubFlow })
                .ToListAsync(ct);

            foreach ((FlowStep step, SubFlowReference subFlow) in schema.SubFlows)
            {
                Flow? target = FindSubFlow(flows, subFlow);
                if (target == null)
                {
                    warnings.Add(Diagnostic.Warning(DiagnosticCodeEnum.SUB_FLOW_UNKNOWN, subFlow.Line, 1,
                        $"No flow here is \"{subFlow.Name}\", so this step has nothing to execute until that flow is imported or another is picked."));
                    continue;
                }

                if (!target.IsSubFlow)
                {
                    warnings.Add(Diagnostic.Warning(DiagnosticCodeEnum.SUB_FLOW_NOT_CALLABLE, subFlow.Line, 1,
                        $"\"{target.Name}\" is a flow, not a sub-flow, so this step has nothing to execute until it is made one and picked."));
                    continue;
                }

                step.SubFlowId = target.Id;
            }

            return warnings;
        }

        /// <summary>
        /// Marks a flow as callable. One way on purpose: a caller's SubFlowId can then never point
        /// at something that has stopped being invokable, which is what removes every stale caller
        /// case from the rest of the feature.
        /// </summary>
        public async Task<ResultDto<bool>> PromoteToSubFlowAsync(int id, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);

            Flow? flow = await dbContext.Flows.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (flow == null)
                return ResultDto<bool>.Failure("That flow no longer exists.");

            flow.IsSubFlow = true;
            await dbContext.SaveChangesAsync(ct);
            _flowChangeQueue.Changed(id);

            return ResultDto<bool>.Success(true);
        }

        /// <summary>
        /// What an import of a flow with this Id and name would meet, read the way ReplaceAsync
        /// decides it: the flow with the Id is replaced, and a name another flow has refuses it.
        /// </summary>
        public async Task<FlowScriptImportTargetDto> GetImportTargetAsync(Guid publicId, string name, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);

            Flow? existing = await dbContext.Flows.AsNoTracking().FirstOrDefaultAsync(x => x.PublicId == publicId && !x.IsDeleted, ct);

            FlowScriptImportTargetDto target = new FlowScriptImportTargetDto();
            if (existing != null)
            {
                target.FlowId = existing.Id;
                target.FlowName = existing.Name;
                target.ExecutionCount = await dbContext.Executions.CountAsync(x => x.FlowId == existing.Id && !x.IsDeleted, ct);
            }

            target.NameTaken = await ValidateNameIsFreeAsync(dbContext, name, existing?.Id ?? 0, ct);
            return target;
        }

        // Saves more than once, so in a transaction: an import that fails part way leaves the flow
        // as it was.
        public async Task<ResultDto<(int FlowId, FlowValidationResultDto Validation)>> ReplaceAsync(FlowScriptSchema schema, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);
            await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(ct);

            ResultDto<(int FlowId, FlowValidationResultDto Validation)> replaced = await ReplaceAsync(dbContext, schema, ct);
            await transaction.CommitAsync(ct);

            if (replaced.IsSuccess)
                _flowChangeQueue.Changed(replaced.Data.FlowId);

            return replaced;
        }

        /// <summary>
        /// The import's write path: the flow's rows swapped for the linked rows a script reads into,
        /// saved as one graph, then validated. The flow row itself stays, for its execution history,
        /// and a flow with errors is saved and shows them.
        /// </summary>
        public async Task<ResultDto<(int FlowId, FlowValidationResultDto Validation)>> ReplaceAsync(AppDbContext dbContext, FlowScriptSchema schema, CancellationToken ct)
        {
            // A deleted flow stays deleted: the script comes back as a new flow.
            Flow? existing = await dbContext.Flows.FirstOrDefaultAsync(x => x.PublicId == schema.Flow.PublicId && !x.IsDeleted, ct);

            string? taken = await ValidateNameIsFreeAsync(dbContext, schema.Flow.Name, existing?.Id ?? 0, ct);
            if (taken != null)
                return ResultDto<(int FlowId, FlowValidationResultDto Validation)>.Failure(taken);

            // Saved on its own first: RootId names the flow by id, with no link EF could fill it from.
            // A hidden flow imported is back on the current branch.
            Flow flow = existing ?? schema.Flow;
            flow.Name = schema.Flow.Name;
            flow.Description = schema.Flow.Description;
            flow.IsHidden = false;

            // A file with no Kind line keeps what the flow was. A sub-flow stays one: its
            // callers point at it, which is why making one is one way.
            if (schema.HasKind)
            {
                flow.IsQaTest = schema.Flow.IsQaTest;
                flow.IsSubFlow = flow.IsSubFlow || schema.Flow.IsSubFlow;
            }

            if (existing == null)
                dbContext.Flows.Add(flow);

            await dbContext.SaveChangesAsync(ct);

            if (existing != null)
            {
                await KeepSecretValuesAsync(dbContext, flow.Id, schema.Inputs, ct);

                await dbContext.FlowSteps.Where(x => x.RootId == flow.Id).ExecuteDeleteAsync(ct);
                await dbContext.FlowTemplates.Where(x => x.FlowId == flow.Id).ExecuteDeleteAsync(ct);
                await dbContext.FlowPoints.Where(x => x.FlowId == flow.Id).ExecuteDeleteAsync(ct);
                await dbContext.FlowAreas.Where(x => x.FlowId == flow.Id).ExecuteDeleteAsync(ct);
                await dbContext.FlowInputs.Where(x => x.FlowId == flow.Id).ExecuteDeleteAsync(ct);
            }

            foreach (FlowInput input in schema.Inputs)
                input.FlowId = flow.Id;

            dbContext.FlowInputs.AddRange(schema.Inputs);
            FlowAreaDataService.Add(dbContext, flow, schema.Areas);
            FlowPointDataService.Add(dbContext, flow, schema.Points);
            FlowStepDataService.AddTree(dbContext, flow, schema.Steps, TakenNames(schema));

            // One save for the whole graph: EF inserts in dependency order and fills every key from
            // the links.
            await dbContext.SaveChangesAsync(ct);

            FlowValidationResultDto validation = await ValidateAsync(dbContext, flow.Id, ct);

            return ResultDto<(int FlowId, FlowValidationResultDto Validation)>.Success((flow.Id, validation));
        }

        /// <summary>
        /// Inside a branch switch: hides the flows the branch does not have. Their rows stay, for
        /// their executions, and a branch that has them imports them back.
        /// </summary>
        public static Task HideAsync(AppDbContext dbContext, IReadOnlyCollection<Guid> publicIds, CancellationToken ct)
        {
            return dbContext.Flows
                .Where(x => publicIds.Contains(x.PublicId) && !x.IsDeleted)
                .ExecuteUpdateAsync(x => x.SetProperty(flow => flow.IsHidden, true), ct);
        }

        /// <summary>
        /// Inside a branch switch, before its flows are replaced: each is named by its Id for the
        /// moment, so two the branch swapped names between do not refuse each other. Replacing
        /// names each again.
        /// </summary>
        public static async Task ReleaseNamesAsync(AppDbContext dbContext, IReadOnlyCollection<Guid> publicIds, CancellationToken ct)
        {
            List<Flow> flows = await dbContext.Flows.Where(x => publicIds.Contains(x.PublicId) && !x.IsDeleted).ToListAsync(ct);

            foreach (Flow flow in flows)
                flow.Name = flow.PublicId.ToString();

            await dbContext.SaveChangesAsync(ct);
        }

        /// <summary>
        /// Lifts a step and everything under it into a new sub-flow, leaving a SUB_FLOW step in its
        /// place.
        ///
        /// The rows are moved, not copied. Ids survive, so a reference between two extracted steps
        /// keeps resolving with no remapping. Only RootId, and the parentage of the step at the top,
        /// change. That is also why a reference crossing the boundary - a step picked, or a step's
        /// value written {{name}} - is the one case that has to be refused rather than fixed up:
        /// everything else takes care of itself.
        ///
        /// Search areas, points, templates and inputs are the exception. Those belong to a flow, so
        /// the ones the moved steps use are copied into the new sub-flow and the steps repointed,
        /// which is what makes it self contained enough to call from anywhere.
        ///
        /// Saves more than once, so in a transaction. Every refusal comes before the first save.
        /// </summary>
        public async Task<ResultDto<ExtractSubFlowResultDto>> ExtractSubFlowAsync(ExtractSubFlowDto dto, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);
            await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(ct);

            FlowStep? head = await dbContext.FlowSteps.FirstOrDefaultAsync(x => x.Id == dto.FlowStepId, ct);
            if (head == null)
                return ResultDto<ExtractSubFlowResultDto>.Failure("That step no longer exists.");

            if (TreeStepHelper.IsBranchChild(head.FlowStepType))
                return ResultDto<ExtractSubFlowResultDto>.Failure("Success and Failure belong to the step above them and cannot be extracted on their own.");

            List<FlowStep> steps = await dbContext.FlowSteps
                .Where(x => x.RootId == head.RootId)
                .ToListAsync(ct);

            HashSet<int> moving = TreeStepMoveHelper.GetDescendantIds(steps, head.Id);
            moving.Add(head.Id);

            // Validate that a step doesnt reference a step outside of the subflow.
            string? crossing = FindCrossingReference(steps, moving) ?? FindCrossingVariable(steps, moving);
            if (crossing != null)
                return ResultDto<ExtractSubFlowResultDto>.Failure(crossing);

            string? taken = await ValidateNameIsFreeAsync(dbContext, dto.Name.Trim(), 0, ct);
            if (taken != null)
                return ResultDto<ExtractSubFlowResultDto>.Failure(taken);

            string sourceName = await dbContext.Flows
                .Where(x => x.Id == dto.SourceRootId)
                .Select(x => x.Name)
                .FirstOrDefaultAsync(ct) ?? "another flow";

            Flow subFlow = new Flow
            {
                Name = dto.Name.Trim(),
                IsSubFlow = true,
                Description = $"Extracted from {sourceName}.",
            };

            dbContext.Flows.Add(subFlow);
            await dbContext.SaveChangesAsync(ct);

            List<FlowStep> moved = steps.Where(x => moving.Contains(x.Id)).ToList();

            await CopyAreasAndPointsAsync(dbContext, subFlow, moved, ct);
            await CopyTemplatesAsync(dbContext, subFlow, moved, ct);
            await CopyInputsAsync(dbContext, head.RootId, subFlow, moved, ct);

            foreach (FlowStep step in moved)
                step.RootId = subFlow.Id;

            // Only the head changes parentage: everything below it keeps pointing at its own
            // parent, which came along.
            head.ParentFlowStepId = null;
            head.ParentFlowStep = null;
            head.FlowId = subFlow.Id;
            head.OrderNumber = 0;

            // Saved before the placeholder is named, so the steps that left are not in its way.
            await dbContext.SaveChangesAsync(ct);

            FlowStep placeholder = new FlowStep
            {
                Name = dto.Name.Trim(),
                FlowStepType = FlowStepTypeEnum.SUB_FLOW,
                RootId = dto.SourceRootId,
                SubFlowId = subFlow.Id,
                FlowId = dto.SourceFlowId,
                ParentFlowStepId = dto.SourceParentFlowStepId,
                OrderNumber = dto.SourceOrderNumber,
            };

            await FlowStepDataService.CreateAsync(dbContext, placeholder, [], ct);

            RenumberSource(steps, moving, placeholder, dto);
            await dbContext.SaveChangesAsync(ct);
            await FlowTemplateDataService.RemoveUnusedAsync(dbContext, dto.SourceRootId, ct);
            await transaction.CommitAsync(ct);
            _flowChangeQueue.Changed(dto.SourceRootId);
            _flowChangeQueue.Changed(subFlow.Id);

            return ResultDto<ExtractSubFlowResultDto>.Success(new ExtractSubFlowResultDto
            {
                SubFlowId = subFlow.Id,
                FlowStepId = placeholder.Id,
                MovedCount = moved.Count,
            });
        }


        // ================================================================
        // Private methods - the name
        // ================================================================

        // The name is the flow's file name, and Windows and macOS ignore case, so "Login" and
        // "login" would be one file. Compared here rather than in SQL, which folds only A to Z. A
        // hidden flow has no file on this branch, so its name is free here.
        private static async Task<string?> ValidateNameIsFreeAsync(AppDbContext dbContext, string name, int flowId, CancellationToken ct)
        {
            List<string> names = await dbContext.Flows
                .Where(x => x.Id != flowId && !x.IsHidden)
                .Select(x => x.Name)
                .ToListAsync(ct);

            string? taken = names.FirstOrDefault(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            if (taken == null)
                return null;

            return $"Another flow is already called \"{taken}\". A flow's name is its file name, and Windows and macOS ignore case.";
        }

        // What an imported file names: its areas, points, inputs and the steps it writes a name for.
        private static HashSet<string> TakenNames(FlowScriptSchema schema)
        {
            IEnumerable<string> stepNames = schema.Steps
                .Where(x => !TreeStepHelper.IsBranchChild(x.FlowStepType) && !FlowStepNameHelper.IsNamedBySettings(x.FlowStepType))
                .Select(x => x.Name);

            return schema.Areas.Select(x => x.Name)
                .Concat(schema.Points.Select(x => x.Name))
                .Concat(schema.Inputs.Select(x => x.Name))
                .Concat(stepNames)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        // A script never holds a secret's value, so a secret still called the same keeps the saved one.
        private static async Task KeepSecretValuesAsync(AppDbContext dbContext, int flowId, IReadOnlyList<FlowInput> inputs, CancellationToken ct)
        {
            List<FlowInput> saved = await dbContext.FlowInputs
                .AsNoTracking()
                .Where(x => x.FlowId == flowId && x.IsSecret && x.SecretValue != string.Empty)
                .ToListAsync(ct);

            foreach (FlowInput input in inputs.Where(x => x.IsSecret && x.SecretValue.Length == 0))
            {
                FlowInput? same = saved.FirstOrDefault(x => string.Equals(x.Name, input.Name, StringComparison.OrdinalIgnoreCase));
                if (same != null)
                    input.SecretValue = same.SecretValue;
            }
        }

        // By Id first, since either side may have renamed it; then by the name, which no two flows
        // share.
        private static Flow? FindSubFlow(List<Flow> flows, SubFlowReference subFlow)
        {
            if (subFlow.PublicId != null)
            {
                Flow? byId = flows.FirstOrDefault(x => x.PublicId == subFlow.PublicId);
                if (byId != null)
                    return byId;
            }

            return flows.FirstOrDefault(x => string.Equals(x.Name, subFlow.Name, StringComparison.OrdinalIgnoreCase));
        }


        // ================================================================
        // Private methods - clone
        // ================================================================

        // Each copy is the row itself, loaded untracked with its id cleared, so no column can be left
        // behind. The copies are linked to each other, and the save turns the links into keys. Each
        // table's copies are keyed by the id they were copied from, for the rows that point at them.

        private static async Task<Dictionary<int, FlowArea>> CloneAreasAsync(AppDbContext dbContext, int sourceFlowId, int cloneFlowId, CancellationToken ct)
        {
            List<FlowArea> areas = await dbContext.FlowAreas.AsNoTracking().Where(x => x.FlowId == sourceFlowId).ToListAsync(ct);
            Dictionary<int, FlowArea> copies = areas.ToDictionary(x => x.Id);

            foreach (FlowArea copy in areas)
            {
                int? parentId = copy.ParentFlowAreaId;

                copy.Id = 0;
                copy.FlowId = cloneFlowId;
                copy.UpdatedOn = null;
                copy.ParentFlowAreaId = null;

                if (parentId != null)
                    copy.ParentFlowArea = copies[parentId.Value];
            }

            dbContext.FlowAreas.AddRange(areas);
            return copies;
        }

        private static async Task<Dictionary<int, FlowPoint>> ClonePointsAsync(AppDbContext dbContext, int sourceFlowId, int cloneFlowId, Dictionary<int, FlowArea> areas, CancellationToken ct)
        {
            List<FlowPoint> points = await dbContext.FlowPoints.AsNoTracking().Where(x => x.FlowId == sourceFlowId).ToListAsync(ct);
            Dictionary<int, FlowPoint> copies = points.ToDictionary(x => x.Id);

            foreach (FlowPoint copy in points)
            {
                int? areaId = copy.FlowAreaId;

                copy.Id = 0;
                copy.FlowId = cloneFlowId;
                copy.UpdatedOn = null;
                copy.FlowAreaId = null;

                if (areaId != null)
                    copy.FlowArea = areas[areaId.Value];
            }

            dbContext.FlowPoints.AddRange(points);
            return copies;
        }

        // One copy a picture, however many steps share it, as the flow has one.
        private static async Task<Dictionary<int, FlowTemplate>> CloneTemplatesAsync(AppDbContext dbContext, int sourceFlowId, int cloneFlowId, CancellationToken ct)
        {
            List<FlowTemplate> pictures = await dbContext.FlowTemplates.AsNoTracking().Where(x => x.FlowId == sourceFlowId).ToListAsync(ct);
            Dictionary<int, FlowTemplate> copies = pictures.ToDictionary(x => x.Id);

            foreach (FlowTemplate copy in pictures)
            {
                copy.Id = 0;
                copy.FlowId = cloneFlowId;
                copy.UpdatedOn = null;
            }

            dbContext.FlowTemplates.AddRange(pictures);
            return copies;
        }

        // A secret's saved value comes too, since it is the same value on the same machine.
        private static async Task CloneInputsAsync(AppDbContext dbContext, int sourceFlowId, int cloneFlowId, CancellationToken ct)
        {
            List<FlowInput> inputs = await dbContext.FlowInputs.AsNoTracking().Where(x => x.FlowId == sourceFlowId).ToListAsync(ct);

            foreach (FlowInput copy in inputs)
            {
                copy.Id = 0;
                copy.FlowId = cloneFlowId;
                copy.UpdatedOn = null;
            }

            dbContext.FlowInputs.AddRange(inputs);
        }

        // A reference only ever points at a step above it, so the copies hold no cycle for the save to break.
        private static async Task CloneStepsAsync(AppDbContext dbContext, int sourceFlowId, int cloneFlowId, Dictionary<int, FlowArea> areas, Dictionary<int, FlowPoint> points, Dictionary<int, FlowTemplate> pictures, CancellationToken ct)
        {
            List<FlowStep> steps = await dbContext.FlowSteps
                .AsNoTracking()
                .Include(x => x.FlowStepTemplates)
                .Where(x => x.RootId == sourceFlowId)
                .ToListAsync(ct);

            Dictionary<int, FlowStep> copies = steps.ToDictionary(x => x.Id);

            foreach (FlowStep copy in steps)
            {
                int? parentId = copy.ParentFlowStepId;
                int? referenceId = copy.FlowStepReferenceId;
                int? referenceEndId = copy.FlowStepReferenceEndId;
                int? areaId = copy.FlowAreaId;
                int? pointId = copy.FlowPointId;
                int? pointEndId = copy.FlowPointEndId;

                copy.Id = 0;
                copy.RootId = cloneFlowId;
                copy.UpdatedOn = null;
                copy.ParentFlowStepId = null;
                copy.FlowStepReferenceId = null;
                copy.FlowStepReferenceEndId = null;
                copy.FlowAreaId = null;
                copy.FlowPointId = null;
                copy.FlowPointEndId = null;

                // A step is either one of the flow's own or under another step, never both.
                if (copy.FlowId != null)
                    copy.FlowId = cloneFlowId;

                if (parentId != null)
                    copy.ParentFlowStep = copies[parentId.Value];

                if (referenceId != null)
                    copy.FlowStepReference = copies[referenceId.Value];

                if (referenceEndId != null)
                    copy.FlowStepReferenceEnd = copies[referenceEndId.Value];

                if (areaId != null)
                    copy.FlowArea = areas[areaId.Value];

                if (pointId != null)
                    copy.FlowPoint = points[pointId.Value];

                if (pointEndId != null)
                    copy.FlowPointEnd = points[pointEndId.Value];

                foreach (FlowStepTemplate link in copy.FlowStepTemplates)
                {
                    int pictureId = link.FlowTemplateId;

                    link.Id = 0;
                    link.UpdatedOn = null;
                    link.FlowStepId = 0;
                    link.FlowStep = copy;
                    link.FlowTemplateId = 0;
                    link.FlowTemplate = pictures[pictureId];
                }
            }

            dbContext.FlowSteps.AddRange(steps);
        }


        // ================================================================
        // Private methods - extraction
        // ================================================================

        // A step referencing a step outside the subflow is not allowed. 
        private static string? FindCrossingReference(IReadOnlyList<FlowStep> steps, HashSet<int> moving)
        {
            Dictionary<int, string> nameById = steps.ToDictionary(x => x.Id, x => x.Name);

            foreach (FlowStep step in steps)
            {
                foreach (int? referenceId in new[] { step.FlowStepReferenceId, step.FlowStepReferenceEndId })
                {
                    if (referenceId is not int target || !nameById.ContainsKey(target))
                        continue;

                    if (moving.Contains(step.Id) == moving.Contains(target))
                        continue;

                    string where = "is being extracted";
                    if (moving.Contains(step.Id))
                        where = "is staying behind";

                    return $"\"{step.Name}\" reads the result of \"{nameById[target]}\", which {where}. Move it in, or point that step somewhere else, then extract again.";
                }
            }

            return null;
        }

        // The same for a step's value written {{name}}: a sub-flow's steps are not its caller's, so
        // neither side could fill it in. Inputs are copied instead, so only steps are looked for.
        private static string? FindCrossingVariable(IReadOnlyList<FlowStep> steps, HashSet<int> moving)
        {
            ILookup<string, FlowStep> stepsByName = steps
                .Where(x => !TreeStepHelper.IsBranchChild(x.FlowStepType) && x.Name.Trim().Length > 0)
                .ToLookup(x => x.Name.Trim(), StringComparer.OrdinalIgnoreCase);

            foreach (FlowStep step in steps)
            {
                foreach (string name in TypedNames([step]))
                {
                    FlowStep? source = stepsByName[name].FirstOrDefault();
                    if (source == null || moving.Contains(step.Id) == moving.Contains(source.Id))
                        continue;

                    string where = "is being extracted";
                    if (moving.Contains(step.Id))
                        where = "is staying behind";

                    string written = "{{" + name + "}}";
                    return $"\"{step.Name}\" uses {written}, the value of \"{source.Name}\", which {where}. Move it in, or take {written} out of that step, then extract again.";
                }
            }

            return null;
        }

        // Every {{name}} the steps write.
        private static HashSet<string> TypedNames(IEnumerable<FlowStep> steps)
        {
            return steps
                .SelectMany(VariableTranslator.VariableBearingText)
                .SelectMany(VariableTranslator.Names)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        // Areas and points belong to a flow, so the moved steps would keep pointing at ones the
        // sub-flow cannot list or edit. Copied rather than shared: a sub-flow meant to be reused
        // should not change when the flow it came from is edited.
        //
        // A copy is the row itself, loaded untracked with its id cleared, so no column can be left
        // behind. The copies are linked to each other and the moved steps to the copies, and the
        // next save turns the links into keys.
        private static async Task CopyAreasAndPointsAsync(AppDbContext dbContext, Flow subFlow, List<FlowStep> moved, CancellationToken ct)
        {
            HashSet<int> pointIds = moved
                .SelectMany(x => new[] { x.FlowPointId, x.FlowPointEndId })
                .Where(x => x != null)
                .Select(x => x!.Value)
                .ToHashSet();

            List<FlowPoint> points = await dbContext.FlowPoints.AsNoTracking().Where(x => pointIds.Contains(x.Id)).ToListAsync(ct);

            // The areas the steps search in, and the ones the points are measured from.
            HashSet<int> areaIds = moved.Select(x => x.FlowAreaId)
                .Concat(points.Select(x => x.FlowAreaId))
                .Where(x => x != null)
                .Select(x => x!.Value)
                .ToHashSet();

            List<FlowArea> areas = await AreasWithParentsAsync(dbContext, areaIds, ct);

            Dictionary<int, FlowArea> areaCopies = areas.ToDictionary(x => x.Id);
            foreach (FlowArea copy in areas)
            {
                int? parentId = copy.ParentFlowAreaId;

                copy.Id = 0;
                copy.FlowId = subFlow.Id;
                copy.UpdatedOn = null;
                copy.ParentFlowAreaId = null;

                if (parentId != null)
                    copy.ParentFlowArea = areaCopies[parentId.Value];
            }

            Dictionary<int, FlowPoint> pointCopies = points.ToDictionary(x => x.Id);
            foreach (FlowPoint copy in points)
            {
                int? areaId = copy.FlowAreaId;

                copy.Id = 0;
                copy.FlowId = subFlow.Id;
                copy.UpdatedOn = null;
                copy.FlowAreaId = null;

                if (areaId != null)
                    copy.FlowArea = areaCopies[areaId.Value];
            }

            dbContext.FlowAreas.AddRange(areas);
            dbContext.FlowPoints.AddRange(points);

            foreach (FlowStep step in moved)
            {
                if (step.FlowAreaId != null)
                    step.FlowArea = areaCopies[step.FlowAreaId.Value];

                if (step.FlowPointId != null)
                    step.FlowPoint = pointCopies[step.FlowPointId.Value];

                if (step.FlowPointEndId != null)
                    step.FlowPointEnd = pointCopies[step.FlowPointEndId.Value];
            }
        }

        // Templates belong to a flow too, and are copied for the same reason. The moved steps' links
        // point at the copies; a template the source flow no longer uses goes after the save.
        private static async Task CopyTemplatesAsync(AppDbContext dbContext, Flow subFlow, List<FlowStep> moved, CancellationToken ct)
        {
            HashSet<int> movedIds = moved.Select(x => x.Id).ToHashSet();
            List<FlowStepTemplate> links = await dbContext.FlowStepTemplates.Where(x => movedIds.Contains(x.FlowStepId)).ToListAsync(ct);

            HashSet<int> pictureIds = links.Select(x => x.FlowTemplateId).ToHashSet();
            List<FlowTemplate> pictures = await dbContext.FlowTemplates.AsNoTracking().Where(x => pictureIds.Contains(x.Id)).ToListAsync(ct);

            Dictionary<int, FlowTemplate> copies = pictures.ToDictionary(x => x.Id);
            foreach (FlowTemplate copy in pictures)
            {
                copy.Id = 0;
                copy.FlowId = subFlow.Id;
                copy.UpdatedOn = null;
            }

            dbContext.FlowTemplates.AddRange(pictures);

            foreach (FlowStepTemplate link in links)
                link.FlowTemplate = copies[link.FlowTemplateId];
        }

        // Inputs belong to a flow too: the ones the moved steps type are copied whole, a secret's
        // saved value with them, since it is the same value on the same machine. The flow keeps its
        // own, as it keeps its areas, and a sub-flow called from it is still given the flow's value.
        private static async Task CopyInputsAsync(AppDbContext dbContext, int sourceRootId, Flow subFlow, List<FlowStep> moved, CancellationToken ct)
        {
            HashSet<string> typed = TypedNames(moved);

            List<FlowInput> inputs = await dbContext.FlowInputs
                .AsNoTracking()
                .Where(x => x.FlowId == sourceRootId)
                .OrderBy(x => x.OrderNumber)
                .ToListAsync(ct);

            List<FlowInput> copies = inputs.Where(x => typed.Contains(x.Name.Trim())).ToList();
            for (int i = 0; i < copies.Count; i++)
            {
                copies[i].Id = 0;
                copies[i].FlowId = subFlow.Id;
                copies[i].UpdatedOn = null;
                copies[i].OrderNumber = i;
            }

            dbContext.FlowInputs.AddRange(copies);
        }

        // The areas asked for and every area above them, however deep, so each copy has its
        // parent's copy to sit in.
        private static async Task<List<FlowArea>> AreasWithParentsAsync(AppDbContext dbContext, HashSet<int> areaIds, CancellationToken ct)
        {
            List<FlowArea> areas = new List<FlowArea>();
            HashSet<int> pending = areaIds;

            while (pending.Count > 0)
            {
                List<FlowArea> loaded = await dbContext.FlowAreas.AsNoTracking().Where(x => pending.Contains(x.Id)).ToListAsync(ct);
                areas.AddRange(loaded);

                pending = loaded
                    .Where(x => x.ParentFlowAreaId != null && areas.All(y => y.Id != x.ParentFlowAreaId))
                    .Select(x => x.ParentFlowAreaId!.Value)
                    .ToHashSet();
            }

            return areas;
        }

        // Closes the gap the extraction left, with the placeholder standing where it was.
        private static void RenumberSource(IReadOnlyList<FlowStep> steps, HashSet<int> moving, FlowStep placeholder, ExtractSubFlowDto dto)
        {
            List<FlowStep> siblings;
            if (dto.SourceParentFlowStepId != null)
                siblings = steps.Where(x => !moving.Contains(x.Id) && x.ParentFlowStepId == dto.SourceParentFlowStepId).ToList();
            else
                siblings = steps.Where(x => !moving.Contains(x.Id) && x.ParentFlowStepId == null && x.FlowId == dto.SourceFlowId).ToList();

            siblings.Add(placeholder);

            TreeStepMoveHelper.ApplyOrder(siblings, placeholder, dto.SourceOrderNumber);
        }
    }
}
