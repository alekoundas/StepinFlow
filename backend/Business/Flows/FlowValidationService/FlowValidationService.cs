using Business.Flows.FlowValidationService.Rules;
using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Ports;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Business.Flows.FlowValidationService
{
    /// <summary>
    /// Per flow validate tree structre, flow step field validity and flow portability.
    /// </summary>
    internal sealed class FlowValidationService : IFlowValidationService
    {
        private const string SECRET_SET = "set";

        private readonly IOcrService _ocrService;
        private readonly IProcessService _processService;
        private readonly IScreenService _screenService;
        private readonly ISystemPermissionService _systemPermissionService;

        public FlowValidationService(IOcrService ocrService, IProcessService processService, IScreenService screenService, ISystemPermissionService systemPermissionService)
        {
            _ocrService = ocrService;
            _processService = processService;
            _screenService = screenService;
            _systemPermissionService = systemPermissionService;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>
        /// Load the whole flow tree and do the actual validation by calling "Validate()".
        /// </summary>
        public async Task<FlowValidationResultDto> ValidateAsync(AppDbContext dbContext, int flowId, CancellationToken ct)
        {
            LoadedFlows loaded = await LoadAsync(dbContext, [flowId], ct);
            Flow flow = loaded.Flows[flowId];

            return Validate(loaded.StepsByFlow[flowId].ToList(), loaded.TemplateCounts, flow.FlowAreas.ToList(), flow.FlowPoints.ToList(), flow.FlowInputs.ToList(), FlowNames(flow), loaded.WebhooklessBots, flow.IsQaTest);
        }

        /// <summary>
        /// Load the whole flow tree for all FlowIds and do the actual validation by calling "Validate()".
        /// </summary>
        public async Task<IReadOnlyDictionary<int, FlowValidationResultDto>> ValidateAsync(AppDbContext dbContext, IReadOnlyList<int> flowIds, CancellationToken ct)
        {
            LoadedFlows loaded = await LoadAsync(dbContext, flowIds, ct);
            Dictionary<int, FlowValidationResultDto> results = new Dictionary<int, FlowValidationResultDto>();

            foreach (Flow flow in loaded.Flows.Values)
                results[flow.Id] = Validate(loaded.StepsByFlow[flow.Id].ToList(), loaded.TemplateCounts, flow.FlowAreas.ToList(), flow.FlowPoints.ToList(), flow.FlowInputs.ToList(), FlowNames(flow), loaded.WebhooklessBots, flow.IsQaTest);

            return results;
        }

        /// <summary>
        /// Validate flow against tree structre, flow step field validity and flow portability
        /// </summary>
        public FlowValidationResultDto Validate(
            IReadOnlyList<FlowStep> steps,
            IReadOnlyDictionary<int, int> templateCountByStepId,
            IReadOnlyList<FlowArea> areas,
            IReadOnlyList<FlowPoint> points,
            IReadOnlyList<FlowInput> inputs,
            IReadOnlyList<string> flowNames,
            IReadOnlyDictionary<int, string> webhooklessBots,
            bool isQaTest)
        {
            FlowValidationResultDto result = new FlowValidationResultDto();

            List<FlowStep> everyAuthored = steps
                .Where(x => !TreeStepHelper.IsBranchChild(x.FlowStepType))
                .ToList();

            // Validate step count.
            if (everyAuthored.Count == 0)
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.FLOW_HAS_NO_STEPS,
                    Message = "This flow has no steps yet.",
                });
                result.HasErrors = true;
                return result;
            }


            // A disabled step is not executed, so what is wrong with it stops nothing.
            List<FlowStep> enabled = TreeStepHelper.WithoutDisabled(steps);
            List<FlowStep> authored = enabled
                .Where(x => !TreeStepHelper.IsBranchChild(x.FlowStepType))
                .ToList();

            Dictionary<int, StepChainNode> byStepId = steps.ToDictionary(x => x.Id, x => new StepChainNode(x.Id, x.ParentFlowStepId, x.FlowStepType, x.Name, x.OrderNumber, x.SearchMode));
            ILookup<int?, FlowStep> childrenByParentId = steps.ToLookup(x => x.ParentFlowStepId);

            FlowStepValidator.Validate(authored, templateCountByStepId, areas, InstalledReaders(authored), MissingPrograms(authored, areas), webhooklessBots, result);
            FlowStructureValidator.Validate(authored, everyAuthored, byStepId, childrenByParentId, flowNames, result);
            FlowPortabilityValidator.Validate(authored, areas, points, ConnectedMonitors(areas), result);
            FlowInputValidator.Validate(authored, inputs, result);

            if (isQaTest)
                FlowQaTestValidator.Validate(enabled, result);

            Locate(result, steps);

            result.HasErrors = result.Issues.Any(x => x.Severity == ValidationSeverityEnum.ERROR);
            return result;
        }




        // ================================================================
        // Private methods
        // ================================================================

        // Looks for the readers' files, so only when the flow reads text.
        private IReadOnlySet<string> InstalledReaders(IReadOnlyList<FlowStep> steps)
        {
            if (!steps.Any(x => x.FlowStepType == FlowStepTypeEnum.SEARCH_TEXT))
                return new HashSet<string>();

            return _ocrService.GetLanguages()
                .Where(x => x.IsInstalled)
                .Select(x => x.Tag)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        // Looks for the programs, so only when the flow launches one. What a {{variable}}, a link or
        // a path relative to the folder it starts in launches is only known when it launches.
        private IReadOnlySet<string> MissingPrograms(IReadOnlyList<FlowStep> steps, IReadOnlyList<FlowArea> areas)
        {
            Dictionary<int, FlowArea> areasById = areas.ToDictionary(x => x.Id);
            HashSet<string> missing = new HashSet<string>();

            IEnumerable<FlowStep> launches = steps.Where(x => x.FlowStepType == FlowStepTypeEnum.SYSTEM_COMMAND && x.ShellCommandMode == ShellCommandModeEnum.LAUNCH_APP);
            foreach (FlowStep step in launches)
            {
                string commandLine = step.ShellCommandValue;
                if (step.FlowAreaId != null && areasById.TryGetValue(step.FlowAreaId.Value, out FlowArea? opens))
                    commandLine = opens.LaunchCommand;

                string program = CommandLineHelper.SplitProgram(commandLine, out _);
                if (program.Length == 0 || program.Contains("{{", StringComparison.Ordinal) || CommandLineHelper.IsLink(program) || IsRelative(program))
                    continue;

                if (_processService.FindProgram(program) == null)
                    missing.Add(program);
            }

            return missing;
        }

        // Looks for the monitors, so only when an area names one. Linux names them only once desktop
        // control is on; until then none is known, so none is told missing.
        private IReadOnlySet<string> ConnectedMonitors(IReadOnlyList<FlowArea> areas)
        {
            HashSet<string> connected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!areas.Any(x => x.Type == FlowAreaTypeEnum.MONITOR && x.MonitorDeviceName.Length > 0))
                return connected;

            if (_systemPermissionService.GetStatus().Desktop.State != PermissionStateEnum.GRANTED)
                return connected;

            foreach (MonitorInfo monitor in _screenService.GetAllMonitors())
                connected.Add(monitor.DeviceId);

            return connected;
        }

        private static bool IsRelative(string program)
        {
            if (Path.IsPathRooted(program))
                return false;

            return program.Contains(Path.DirectorySeparatorChar) || program.Contains(Path.AltDirectorySeparatorChar);
        }

        // Where each issue sits, and in the order the tree shows them, the flow's own first. A step
        // the tree cannot reach goes last.
        private static void Locate(FlowValidationResultDto result, IReadOnlyList<FlowStep> steps)
        {
            Dictionary<int, FlowStep> byId = steps.ToDictionary(x => x.Id);
            ILookup<int?, FlowStep> childrenByParentId = steps.ToLookup(x => x.ParentFlowStepId);
            Dictionary<int, int> treeOrder = TreeOrder(childrenByParentId);

            IEnumerable<FlowValidationIssueDto> stepIssues = result.Issues.Where(x => x.FlowStepId != null);
            foreach (FlowValidationIssueDto issue in stepIssues)
            {
                if (!byId.TryGetValue(issue.FlowStepId!.Value, out FlowStep? step))
                    continue;

                // Bounded by the step count, so a corrupt parent chain cannot spin forever.
                int guard = byId.Count;
                FlowStep? parent = ParentOf(step, byId);

                while (parent != null && guard-- > 0)
                {
                    issue.ParentFlowStepIds.Insert(0, parent.Id);
                    issue.Path.Insert(0, parent.Name);
                    parent = ParentOf(parent, byId);
                }
            }

            result.Issues = result.Issues
                .OrderBy(x => PlaceOf(x, treeOrder))
                .ToList();
        }

        // Each step's place in the order the tree shows them: each step, then what sits under it.
        private static Dictionary<int, int> TreeOrder(ILookup<int?, FlowStep> childrenByParentId)
        {
            Dictionary<int, int> treeOrder = new Dictionary<int, int>();

            // A stack rather than recursion, as in the walker. Null stands for the top of the flow.
            Stack<FlowStep?> pending = new Stack<FlowStep?>();
            pending.Push(null);

            while (pending.Count > 0)
            {
                FlowStep? step = pending.Pop();
                if (step != null)
                    treeOrder[step.Id] = treeOrder.Count;

                List<FlowStep> children = childrenByParentId[step?.Id]
                    .OrderBy(x => x.OrderNumber)
                    .ToList();

                // Last to first, so the first is taken next.
                for (int index = children.Count - 1; index >= 0; index--)
                    pending.Push(children[index]);
            }

            return treeOrder;
        }

        private static FlowStep? ParentOf(FlowStep step, IReadOnlyDictionary<int, FlowStep> byId)
        {
            if (step.ParentFlowStepId == null)
                return null;

            return byId.GetValueOrDefault(step.ParentFlowStepId.Value);
        }

        private static int PlaceOf(FlowValidationIssueDto issue, IReadOnlyDictionary<int, int> treeOrder)
        {
            if (issue.FlowStepId == null)
                return -1;

            if (treeOrder.TryGetValue(issue.FlowStepId.Value, out int place))
                return place;

            return int.MaxValue;
        }

        // Load Flow with its relations.(areas, points and inputs).
        private static async Task<LoadedFlows> LoadAsync(AppDbContext dbContext, IReadOnlyList<int> flowIds, CancellationToken ct)
        {
            List<FlowStep> steps = await dbContext.FlowSteps
                .AsNoTracking()
                .Where(x => flowIds.Contains(x.RootId))
                .ToListAsync(ct);

            // Counted NOT Included! the templates are megabytes, only count matters here.
            Dictionary<int, int> templateCounts = await dbContext.FlowStepTemplates
                .AsNoTracking()
                .Where(x => flowIds.Contains(x.FlowStep.RootId))
                .GroupBy(x => x.FlowStepId)
                .Select(x => new { FlowStepId = x.Key, Count = x.Count() })
                .ToDictionaryAsync(x => x.FlowStepId, x => x.Count, ct);

            // Load Flow with its relations.(areas, points and inputs).
            Dictionary<int, Flow> flows = await dbContext.Flows
                .AsNoTracking()
                .AsSplitQuery()
                .Where(x => flowIds.Contains(x.Id))
                .Select(x => new Flow
                {
                    Id = x.Id,
                    IsQaTest = x.IsQaTest,
                    FlowAreas = x.FlowAreas.Select(area => new FlowArea
                    {
                        Id = area.Id,
                        Name = area.Name,
                        Type = area.Type,
                        ParentFlowAreaId = area.ParentFlowAreaId,
                        ProcessName = area.ProcessName,
                        TitlePattern = area.TitlePattern,
                        TabAddress = area.TabAddress,
                        MonitorDeviceName = area.MonitorDeviceName,
                        LaunchCommand = area.LaunchCommand,
                    }).ToList(),
                    FlowPoints = x.FlowPoints.Select(point => new FlowPoint { Id = point.Id, Name = point.Name, FlowAreaId = point.FlowAreaId }).ToList(),
                    // Whether a secret has a value, never the value itself.
                    FlowInputs = x.FlowInputs.Select(input => new FlowInput
                    {
                        Name = input.Name,
                        IsSecret = input.IsSecret,
                        DefaultValue = input.DefaultValue,
                        SecretValue = input.SecretValue == string.Empty ? string.Empty : SECRET_SET,
                    }).ToList(),
                })
                .ToDictionaryAsync(x => x.Id, ct);

            foreach (int flowId in flowIds.Where(x => !flows.ContainsKey(x)))
                flows[flowId] = new Flow { Id = flowId };

            // By name, for the warning. Only the bots these steps send through, never their webhooks.
            List<int> botIds = steps.Where(x => x.DiscordBotId != null).Select(x => x.DiscordBotId!.Value).Distinct().ToList();
            Dictionary<int, string> webhooklessBots = await dbContext.DiscordBots
                .AsNoTracking()
                .Where(x => botIds.Contains(x.Id) && x.WebhookUrl.Trim() == string.Empty)
                .ToDictionaryAsync(x => x.Id, x => x.Name, ct);

            return new LoadedFlows(flows, steps.ToLookup(x => x.RootId), templateCounts, webhooklessBots);
        }

        // Areas, points and inputs need to be unique between them.
        private static List<string> FlowNames(Flow flow)
        {
            return flow.FlowAreas.Select(x => x.Name)
                .Concat(flow.FlowPoints.Select(x => x.Name))
                .Concat(flow.FlowInputs.Select(x => x.Name))
                .ToList();
        }



        // ================================================================
        // Private records
        // ================================================================

        private sealed record LoadedFlows(Dictionary<int, Flow> Flows, ILookup<int, FlowStep> StepsByFlow, Dictionary<int, int> TemplateCounts, Dictionary<int, string> WebhooklessBots);
    }
}
