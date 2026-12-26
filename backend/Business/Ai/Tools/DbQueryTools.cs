using Core.Catalogs;
using System.ComponentModel;
using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Business.Ai.Tools
{
    /// <summary>
    /// What the model may ask the database.
    ///
    /// Read only, and shaped for reading rather than for the app: a step comes back as the handful
    /// of fields that mean something for the question being asked, not as the fifty five column dto
    /// the forms use. A whole flow at full width would fill the context on the first call.
    ///
    /// Two columns are never selected. The api key and a bot's webhook url are credentials, and the
    /// answer to "what is my api key" should be that nothing here can read it.
    ///
    /// A third is conditional. What a flow was recorded typing is whatever was on screen at the
    /// time - a password into a login form as readily as a search term - so it is redacted unless
    /// this provider may be shown screen data, and not searched either.
    /// </summary>
    internal sealed class DbQueryTools
    {
        private const int MAX_ROWS = 50;
        private const string _redacted = "(hidden)";

        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly bool _canSendScreenData;
        private readonly List<AiChatStepReferenceDto> _seenSteps = new List<AiChatStepReferenceDto>();

        public DbQueryTools(IDbContextFactory<AppDbContext> dbContextFactory, bool canSendScreenData)
        {
            _dbContextFactory = dbContextFactory;
            _canSendScreenData = canSendScreenData;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>The steps returned since this was last asked. Not a tool: the model is never given it.</summary>
        public IReadOnlyList<AiChatStepReferenceDto> TakeSeenSteps()
        {
            List<AiChatStepReferenceDto> taken = _seenSteps.ToList();
            _seenSteps.Clear();

            return taken;
        }

        [Description("Lists flows whose name or description matches the text. Pass an empty string to list every flow. Use this first when the question names a flow.")]
        public async Task<FirstRows<FlowSummary>> SearchFlows([Description("Text to match in the name or description. Empty lists all.")] string text)
        {
            List<string> tokens = SearchPatterns(text);

            // Nothing worth searching for - whitespace included - means the whole list, which is
            // what the description promises for an empty string.
            bool isListAll = tokens.Count == 0;

            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();
            IQueryable<Core.Models.Database.FlowStep> steps = Steps(dbContext);

            IQueryable<FlowSummary> flows = dbContext.Flows
                .AsNoTracking()
                .Where(x => !x.IsHidden)
                .Where(x => isListAll || tokens.Any(t => EF.Functions.Like(x.Name, t) || EF.Functions.Like(x.Description, t)))
                .OrderBy(x => x.Name)
                .Select(x => new FlowSummary(
                    x.Id,
                    x.Name,
                    x.Description,
                    x.IsSubFlow,
                    steps.Count(step => step.RootId == x.Id),
                    x.FlowAreas.Count(),
                    x.FlowPoints.Count()));

            return await FirstRowsAsync(flows);
        }

        [Description("One flow with the areas and points it defines. Areas say which application or monitor the flow works against and what their contents scale with; points say what they are measured from. An area or point with nothing around it is in screen coordinates, and will not survive another screen.")]
        public async Task<FlowDetail?> GetFlow([Description("The flow id, from SearchFlows.")] int flowId)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();
            IQueryable<Core.Models.Database.FlowStep> steps = Steps(dbContext);

            FlowSummary? flow = await dbContext.Flows
                .AsNoTracking()
                .Where(x => x.Id == flowId)
                .Select(x => new FlowSummary(x.Id, x.Name, x.Description, x.IsSubFlow, steps.Count(step => step.RootId == x.Id), 0, 0))
                .FirstOrDefaultAsync();

            if (flow == null)
                return null;

            List<Core.Models.Database.FlowArea> areas = await dbContext.FlowAreas
                .AsNoTracking()
                .Include(x => x.ParentFlowArea)
                .Where(x => x.FlowId == flowId)
                .OrderBy(x => x.Name)
                .ToListAsync();

            List<Core.Models.Database.FlowPoint> points = await dbContext.FlowPoints
                .AsNoTracking()
                .Include(x => x.FlowArea)
                .Where(x => x.FlowId == flowId)
                .OrderBy(x => x.Name)
                .ToListAsync();

            return new FlowDetail(
                flow.Id,
                flow.Name,
                flow.Description,
                flow.IsSubFlow,
                flow.StepCount,
                areas.Select(AreaSummaryOf).ToList(),
                points.Select(PointSummaryOf).ToList());
        }

        [Description("The steps of one flow, in the editor's order. A step is inside the nearest one above it with a smaller Depth: in its SUCCESS or FAILURE branch, as Branch says, or directly in it when there is no Branch, as in a loop. Optionally only those of one step type, without the steps they are inside.")]
        public async Task<FirstRows<FlowStepSummary>> GetFlowSteps(
            [Description("The flow id.")] int flowId,
            [Description("Optional step type, for example SEARCH_IMAGE, SEARCH_TEXT, CURSOR_CLICK, KEYBOARD_INPUT, SYSTEM_COMMAND. Empty returns every step.")] string flowStepType)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            // Success and Failure rows too, since a step's place in the tree goes through them.
            List<Core.Models.Database.FlowStep> tree = await dbContext.FlowSteps
                .AsNoTracking()
                .Where(x => x.RootId == flowId)
                .Select(x => new Core.Models.Database.FlowStep
                {
                    Id = x.Id,
                    ParentFlowStepId = x.ParentFlowStepId,
                    FlowStepType = x.FlowStepType,
                    OrderNumber = x.OrderNumber,
                })
                .ToListAsync();

            List<StepSummary> wanted = await Steps(dbContext)
                .Where(x => x.RootId == flowId)
                .Where(x => flowStepType == "" || x.FlowStepType.ToString() == flowStepType)
                .Select(Projection())
                .ToListAsync();

            Dictionary<int, StepSummary> wantedById = Redact(wanted).ToDictionary(x => x.Id);

            List<FlowStepSummary> found = InEditorOrder(tree)
                .Where(x => wantedById.ContainsKey(x.Step.Id))
                .Select(x => new FlowStepSummary(x.Depth, x.Branch, wantedById[x.Step.Id]))
                .ToList();

            List<FlowStepSummary> steps = found.Take(MAX_ROWS * 4).ToList();

            foreach (FlowStepSummary step in steps)
                RememberStep(step.Step.Id, step.Step.FlowId, step.Step.Name);

            return new FirstRows<FlowStepSummary>(found.Count - steps.Count, steps);
        }

        [Description("Searches every flow's steps for text, across the area each step works in (its name, process and window title), typed text, commands, conditions and step names. Use this for questions like 'which flows use Chrome'. Pass an empty text to list every step of a type.")]
        public async Task<FirstRows<StepSummary>> SearchSteps(
            [Description("Text to look for, for example an application name. Empty lists all.")] string text,
            [Description("Optional step type to narrow to. Empty searches every type.")] string flowStepType)
        {
            List<string> tokens = SearchPatterns(text);
            bool isListAll = tokens.Count == 0;

            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            // Typed text is not searched either when it may not be shown: a search that answers
            // "does any flow type this" confirms a guess just as well as reading it would.
            bool canSearchTypedText = _canSendScreenData;

            IQueryable<StepSummary> found = Steps(dbContext)
                .Where(x => dbContext.Flows.Any(flow => flow.Id == x.RootId && !flow.IsHidden))
                .Where(x => flowStepType == "" || x.FlowStepType.ToString() == flowStepType)
                .Where(x => isListAll || tokens.Any(t =>
                    EF.Functions.Like(x.Name, t) ||
                    (x.FlowArea != null && (EF.Functions.Like(x.FlowArea.Name, t) || EF.Functions.Like(x.FlowArea.ProcessName, t) || EF.Functions.Like(x.FlowArea.TitlePattern, t))) ||
                    (canSearchTypedText && EF.Functions.Like(x.KeyboardInputText, t)) ||
                    EF.Functions.Like(x.ShellCommandValue, t) ||
                    EF.Functions.Like(x.ShellArguments, t) ||
                    EF.Functions.Like(x.ConditionText, t)))
                .OrderBy(x => x.RootId)
                .ThenBy(x => x.Id)
                .Select(Projection());

            FirstRows<StepSummary> steps = await FirstRowsAsync(found);

            foreach (StepSummary step in steps.Rows)
                RememberStep(step.Id, step.FlowId, step.Name);

            return new FirstRows<StepSummary>(steps.LeftOut, Redact(steps.Rows));
        }

        [Description("Everything one step is configured with - only the settings its type actually uses, plus its area and templates where it has them. Use this before suggesting why a step misbehaves.")]
        public async Task<StepDetail?> GetFlowStepDetail([Description("The step id, from GetFlowSteps or SearchSteps.")] int flowStepId)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            Core.Models.Database.FlowStep? step = await dbContext.FlowSteps
                .AsNoTracking()
                .Include(x => x.FlowStepTemplates).ThenInclude(x => x.FlowTemplate)
                .Include(x => x.FlowArea)
                .ThenInclude(x => x!.ParentFlowArea)
                .FirstOrDefaultAsync(x => x.Id == flowStepId);

            if (step == null)
                return null;

            // Get columns with value via Reflection.
            Dictionary<string, object?> settings = new Dictionary<string, object?>();
            foreach (string field in FlowStepFieldCatalog.FieldsFor(step.FlowStepType))
            {
                if (!_canSendScreenData && field == nameof(Core.Models.Database.FlowStep.KeyboardInputText))
                {
                    settings[field] = _redacted;
                    continue;
                }

                object? value = typeof(Core.Models.Database.FlowStep).GetProperty(field)?.GetValue(step);
                settings[field] = value is Enum ? value.ToString() : value;
            }

            if (step.IsDisabled)
                settings[nameof(Core.Models.Database.FlowStep.IsDisabled)] = true;

            AreaSummary? area = null;
            if (step.FlowArea != null)
                area = AreaSummaryOf(step.FlowArea);

            List<TemplateSummary> templates = step.FlowStepTemplates
                .OrderBy(x => x.OrderNumber)
                .Select(x => new TemplateSummary(
                    x.Id,
                    x.FlowTemplate.Name,
                    x.Accuracy,
                    x.FlowTemplate.ClickOffsetX,
                    x.FlowTemplate.ClickOffsetY,
                    x.FlowTemplate.AuthoredFlowAreaWidth,
                    x.FlowTemplate.AuthoredFlowAreaHeight,
                    x.FlowTemplate.AuthoredDpi))
                .ToList();

            RememberStep(step.Id, step.RootId, step.Name);

            return new StepDetail(
                step.Id,
                step.RootId,
                step.Name,
                step.FlowStepType.ToString(),
                settings,
                area,
                templates);
        }

        [Description("Recent executions, newest first. Says whether each finished, was stopped, or ended with an error.")]
        public async Task<FirstRows<ExecutionSummary>> GetExecutions([Description("Optional flow id to narrow to. Zero returns executions of every flow.")] int flowId)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            IQueryable<ExecutionSummary> executions = dbContext.Executions
                .AsNoTracking()
                .Where(x => !x.IsDeleted && (flowId == 0 || x.FlowId == flowId))
                .OrderByDescending(x => x.Id)
                .Select(x => new ExecutionSummary(
                    x.Id,
                    x.FlowId,
                    x.Flow.Name,
                    x.Status.ToString(),
                    x.CreatedOn,
                    x.StepCount,
                    x.ErrorMessage));

            return await FirstRowsAsync(executions);
        }

        [Description("The steps of one execution, in the order they happened. Of a long one only the last 200, with how many came before them. Indent by depth to read it as a tree. Says of each failure whether it ended the execution or was caught by a Failure branch. A step that crashed is not among them: ErroredAtStep names it. An image search's BestScore comes with the template that scored it and that template's own accuracy - read one against the other.")]
        public async Task<LastExecutionSteps> GetExecutionSteps([Description("The execution id, from GetExecutions.")] int executionId)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            // Which failure ended the execution is a fact about the execution, not about any step,
            // so it has to be read before the steps can say what kind of failure they were.
            ExecutionEnd? end = await dbContext.Executions
                .AsNoTracking()
                .Where(x => x.Id == executionId && !x.IsDeleted)
                .Select(x => new ExecutionEnd(x.Status, x.ErrorFlowStepId))
                .FirstOrDefaultAsync();

            if (end == null)
                return new LastExecutionSteps(0, null, []);

            List<ExecutedStep> steps = await dbContext.ExecutionSteps
                .AsNoTracking()
                .Where(x => x.ExecutionId == executionId)
                .OrderByDescending(x => x.Sequence)
                .Take(MAX_ROWS * 4)
                .OrderBy(x => x.Sequence)
                .Select(x => new ExecutedStep(
                    x.Sequence,
                    x.Depth,
                    x.Name,
                    x.FlowStepType.ToString(),
                    x.Outcome,
                    x.FlowStepId,
                    x.DurationMilliseconds,
                    x.Value,
                    x.Message,
                    x.ExitCode,
                    x.BestScore,
                    x.BestTemplateId))
                .ToListAsync();

            // Each template has its own accuracy, so a score is only readable next to the one that
            // produced it. As the template stands now, the way the execution page reads it.
            List<int> templateIds = steps
                .Where(x => x.BestTemplateId != null)
                .Select(x => x.BestTemplateId!.Value)
                .Distinct()
                .ToList();

            Dictionary<int, ClosestTemplate> closest = await dbContext.FlowStepTemplates
                .AsNoTracking()
                .Where(x => templateIds.Contains(x.Id))
                .Select(x => new ClosestTemplate(x.Id, x.FlowTemplate.Name, x.Accuracy))
                .ToDictionaryAsync(x => x.Id);

            await RememberExecutedStepsAsync(dbContext, steps);

            string? erroredAtStep = null;
            if (end.Status == ExecutionStatusEnum.ERRORED)
                erroredAtStep = await ErroredAtStepAsync(dbContext, end.ErrorFlowStepId);

            ExecutedStep? endedBy = EndedBy(steps, end);

            // Sequence counts from zero, so the first one says how many came before it.
            int leftOut = steps.FirstOrDefault()?.Sequence ?? 0;

            List<ExecutionStepSummary> summaries = steps
                .Select(x => new ExecutionStepSummary(
                    x.Sequence,
                    x.Depth,
                    x.Name,
                    x.Type,
                    x.Outcome.ToString(),
                    x == endedBy,
                    x.Outcome == StepOutcomeEnum.FAILURE && x != endedBy,
                    x.DurationMilliseconds,
                    x.Value,
                    x.Message,
                    x.ExitCode,
                    x.BestScore,
                    closest.GetValueOrDefault(x.BestTemplateId ?? 0)?.Name,
                    closest.GetValueOrDefault(x.BestTemplateId ?? 0)?.Accuracy))
                .ToList();

            return new LastExecutionSteps(leftOut, erroredAtStep, summaries);
        }

        [Description("How many steps of each type a flow has. Use this for \"what does this flow mostly do\" instead of listing every step.")]
        public async Task<IReadOnlyList<StepTypeCount>> CountStepsByType([Description("The flow id.")] int flowId)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            return await Steps(dbContext)
                .Where(x => x.RootId == flowId)
                .GroupBy(x => x.FlowStepType)
                .Select(g => new StepTypeCount(g.Key.ToString(), g.Count()))
                .ToListAsync();
        }

        [Description("What a flow verifies: every check it contains, the section it belongs to, whether failing it ends the execution, and what that failure means. Use this for \"what does this flow test\", and before proposing a fix, because a check nothing acts on is the usual reason a flow passes while the application is broken.")]
        public async Task<FirstRows<FlowCheckSummary>> GetFlowChecks([Description("The flow id, from SearchFlows.")] int flowId)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            // Success and Failure rows are kept here, unlike everywhere else in this class: the walk
            // from a check to the End Execution its failure reaches goes straight through them.
            //
            // Not capped either, unlike everywhere else. A truncated tree gives confident wrong
            // answers - a check whose Failure branch was cut looks like one that ends nothing - so
            // the row limit belongs on the checks that come out, not on the steps going in.
            List<Core.Models.Database.FlowStep> steps = await dbContext.FlowSteps
                .AsNoTracking()
                .Where(x => x.RootId == flowId)
                .Select(x => new Core.Models.Database.FlowStep
                {
                    Id = x.Id,
                    ParentFlowStepId = x.ParentFlowStepId,
                    FlowStepType = x.FlowStepType,
                    OrderNumber = x.OrderNumber,
                    Name = x.Name,
                    CodeComment = x.CodeComment,
                    Message = x.Message,
                    EndExecutionAsSuccess = x.EndExecutionAsSuccess,
                    IsDisabled = x.IsDisabled,
                })
                .ToListAsync();

            // A disabled check verifies nothing, and a disabled End Execution ends nothing.
            List<FlowCheckNode> nodes = InEditorOrder(TreeStepHelper.WithoutDisabled(steps))
                .Select(x => x.Step)
                .Select(x => new FlowCheckNode
                {
                    Id = x.Id,
                    ParentFlowStepId = x.ParentFlowStepId,
                    FlowStepType = x.FlowStepType,
                    OrderNumber = x.OrderNumber,
                    Name = x.Name,
                    CodeComment = x.CodeComment,
                    Message = x.Message,
                    EndExecutionAsSuccess = x.EndExecutionAsSuccess,
                })
                .ToList();

            List<FlowCheckSummary> found = FlowCheckListHelper.Build(nodes)
                .Select(x => new FlowCheckSummary(
                    x.FlowStepId,
                    x.Name,
                    x.CodeComment,
                    x.FlowStepType.ToString(),
                    x.StageName,
                    x.IsFatal,
                    x.FailureMessage))
                .ToList();

            List<FlowCheckSummary> checks = found.Take(MAX_ROWS).ToList();

            foreach (FlowCheckSummary check in checks)
                RememberStep(check.FlowStepId, flowId, check.Name);

            return new FirstRows<FlowCheckSummary>(found.Count - checks.Count, checks);
        }

        [Description("How many executions finished, were stopped, or ended with an error. Use this for \"how reliable is this flow\" instead of listing executions.")]
        public async Task<IReadOnlyList<ExecutionOutcomeCount>> CountExecutionOutcomes([Description("Optional flow id. Zero counts executions of every flow.")] int flowId)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            return await dbContext.Executions
                .AsNoTracking()
                .Where(x => !x.IsDeleted && (flowId == 0 || x.FlowId == flowId))
                .GroupBy(x => x.Status)
                .Select(g => new ExecutionOutcomeCount(g.Key.ToString(), g.Count()))
                .ToListAsync();
        }

        [Description("The application settings and their current values, so a problem caused by a setting can be seen. The api key is never included.")]
        public async Task<IReadOnlyList<SettingSummary>> GetSettings()
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            Dictionary<AppSettingKeyEnum, string> stored = await dbContext.AppSettings
                .AsNoTracking()
                .ToDictionaryAsync(x => x.Key, x => x.Value);

            return AppSettingCatalog.All
                .Where(x => x.Kind != AppSettingKindEnum.SECRET)
                .Select(x => new SettingSummary(
                    x.Key.ToString(),
                    x.Label,
                    x.Description,
                    stored.TryGetValue(x.Key, out string? value) ? value : x.DefaultAsText,
                    stored.ContainsKey(x.Key)))
                .ToList();
        }

        [Description("The Discord bots notifications can be sent through. Webhook urls are never included.")]
        public async Task<FirstRows<BotSummary>> GetDiscordBots()
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync();

            IQueryable<BotSummary> bots = dbContext.DiscordBots
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new BotSummary(x.Id, x.Name, x.BotName, x.RateLimitSeconds));

            return await FirstRowsAsync(bots);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The first rows, and how many come after them.
        private static async Task<FirstRows<T>> FirstRowsAsync<T>(IQueryable<T> found)
        {
            List<T> rows = await found.Take(MAX_ROWS).ToListAsync();
            int leftOut = await found.Skip(MAX_ROWS).CountAsync();

            return new FirstRows<T>(leftOut, rows);
        }

        private void RememberStep(int flowStepId, int flowId, string name)
        {
            if (name.Length > 0)
                _seenSteps.Add(new AiChatStepReferenceDto { FlowStepId = flowStepId, FlowId = flowId, Name = name });
        }

        // The one failure that stopped the execution, when one did. Outcome alone says a step failed,
        // not whether that mattered: every other failure was caught by a Failure branch the author
        // wrote on purpose, and an execution can read COMPLETED and still be full of them.
        private static ExecutedStep? EndedBy(List<ExecutedStep> steps, ExecutionEnd end)
        {
            if (end.Status != ExecutionStatusEnum.FAILED || end.ErrorFlowStepId == null)
                return null;

            return steps.FindLast(x => x.FlowStepId == end.ErrorFlowStepId && x.Outcome == StepOutcomeEnum.FAILURE);
        }

        // Null for a step deleted since.
        private async Task<string?> ErroredAtStepAsync(AppDbContext dbContext, int? flowStepId)
        {
            Core.Models.Database.FlowStep? step = await dbContext.FlowSteps
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == flowStepId);

            if (step == null)
                return null;

            RememberStep(step.Id, step.RootId, step.Name);

            return step.Name;
        }

        // Under the name it had when it executed, which is the one the model read. A step deleted
        // since has nothing left to open.
        private async Task RememberExecutedStepsAsync(AppDbContext dbContext, List<ExecutedStep> steps)
        {
            List<int> flowStepIds = steps
                .Where(x => x.FlowStepId != null)
                .Select(x => x.FlowStepId!.Value)
                .Distinct()
                .ToList();

            Dictionary<int, int> flowIds = await dbContext.FlowSteps
                .AsNoTracking()
                .Where(x => flowStepIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.RootId);

            foreach (ExecutedStep step in steps.DistinctBy(x => (x.FlowStepId, x.Name)))
            {
                if (step.FlowStepId != null && flowIds.TryGetValue(step.FlowStepId.Value, out int flowId))
                    RememberStep(step.FlowStepId.Value, flowId, step.Name);
            }
        }

        /// <summary>
        /// A phrase matched a word at a time rather than whole, because "Google Chrome" has to find
        /// chrome.exe and a single LIKE over the phrase never will. Recall bought with precision:
        /// a step matching only "google" comes back too.
        /// </summary>
        private static List<string> SearchPatterns(string text)
        {
            char[] tokenSeparators = [' ', '\t', ',', ';', '/', '\\', '"', '\''];
            int maxSearchTokens = 4; //Enough for "google chrome browser". More words than that is not a search term.
            return text
                .Split(tokenSeparators, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => StripExecutableSuffix(x.Trim().ToLowerInvariant()))
                .Where(x => x.Length >= 2)
                .Distinct()
                .Take(maxSearchTokens)
                .Select(x => $"%{x}%")
                .ToList();
        }

        /// <summary>Typing chrome.exe should find the same rows as typing chrome.</summary>
        private static string StripExecutableSuffix(string token)
        {
            string[] executableSuffixes = [".exe", ".app", ".com"];

            foreach (string suffix in executableSuffixes)
            {
                if (token.Length > suffix.Length && token.EndsWith(suffix, StringComparison.Ordinal))
                    return token[..^suffix.Length];
            }

            return token;
        }

        // What a flow was recorded typing is what was on the screen at the time - a password into a
        // login form as readily as a search term. The recorder cannot tell which, so neither can this.
        private IReadOnlyList<StepSummary> Redact(IReadOnlyList<StepSummary> steps)
        {
            if (_canSendScreenData)
                return steps;

            return steps
                .Select(x => x.TypedText.Length == 0 ? x : new StepSummary(
                x.Id,
                x.FlowId,
                x.Name,
                x.Type,
                x.AreaName,
                _redacted,
                x.Command,
                x.ConditionText,
                x.SubFlowId,
                x.FlowAreaId,
                x.FlowPointId))
                .ToList();
        }

        private static AreaSummary AreaSummaryOf(Core.Models.Database.FlowArea area)
        {
            string monitor = area.MonitorDeviceName;
            if (area.Type == FlowAreaTypeEnum.MONITOR && monitor.Length == 0)
                monitor = "primary";

            return new AreaSummary(
                area.Id,
                area.Name,
                area.Type.ToString(),
                area.ParentFlowArea?.Name,
                ScalesWithOf(area),
                area.AuthoredDpi,
                area.ProcessName,
                area.TitlePattern,
                monitor,
                area.Width,
                area.Height);
        }

        // Said as what it resolves to: null means "whatever the parent says", which the model
        // should not have to work out. AREA carries the game's shape, as the script writes it.
        private static string ScalesWithOf(Core.Models.Database.FlowArea area)
        {
            Core.Models.Database.FlowArea setter = area;
            string from = string.Empty;

            if (area.ScalesWith == null && area.ParentFlowArea?.ScalesWith != null)
            {
                setter = area.ParentFlowArea;
                from = $" (from {area.ParentFlowArea.Name})";
            }

            if (setter.ScalesWith == null)
                return "DPI (default)";

            if (setter.ScalesWith == ScalesWithEnum.AREA)
                return $"AREA {setter.AspectRatioWidth}:{setter.AspectRatioHeight}{from}";

            return $"{setter.ScalesWith.Value}{from}";
        }

        private static PointSummary PointSummaryOf(Core.Models.Database.FlowPoint point)
        {
            return new PointSummary(
                point.Id,
                point.Name,
                point.FlowArea?.Name,
                point.OffsetMode.ToString(),
                point.LocationX,
                point.LocationY,
                point.RatioX,
                point.RatioY,
                point.AuthoredDpi);
        }

        private static IQueryable<Core.Models.Database.FlowStep> Steps(AppDbContext dbContext)
        {
            return dbContext.FlowSteps
                .AsNoTracking()
                .Where(x => x.FlowStepType != FlowStepTypeEnum.SUCCESS && x.FlowStepType != FlowStepTypeEnum.FAILURE);
        }

        // Each step above what it holds, as the editor shows them. The rows of the branches come
        // too, but add no depth of their own: a step in one is one deeper than the step that has it.
        private static List<PlacedStep> InEditorOrder(IReadOnlyCollection<Core.Models.Database.FlowStep> steps)
        {
            // The last one first, since the one pushed last is taken first.
            ILookup<int?, Core.Models.Database.FlowStep> children = steps
                .OrderByDescending(x => x.OrderNumber)
                .ToLookup(x => x.ParentFlowStepId);

            Stack<PlacedStep> pending = new Stack<PlacedStep>();
            foreach (Core.Models.Database.FlowStep step in children[null])
                pending.Push(new PlacedStep(step, 0, null));

            List<PlacedStep> placed = new List<PlacedStep>();
            while (pending.Count > 0)
            {
                PlacedStep current = pending.Pop();
                placed.Add(current);

                int depth = current.Depth + 1;
                string? branch = null;
                if (TreeStepHelper.IsBranchChild(current.Step.FlowStepType))
                {
                    depth = current.Depth;
                    branch = current.Step.FlowStepType.ToString();
                }

                foreach (Core.Models.Database.FlowStep child in children[current.Step.Id])
                    pending.Push(new PlacedStep(child, depth, branch));
            }

            return placed;
        }

        /// <summary>
        /// The fields that answer a question about a step. Every type shares one shape, so a step
        /// that does not use a field simply leaves it empty rather than needing its own type.
        /// </summary>
        private static System.Linq.Expressions.Expression<Func<Core.Models.Database.FlowStep, StepSummary>> Projection()
        {
            return x => new StepSummary(
                x.Id,
                x.RootId,
                x.Name,
                x.FlowStepType.ToString(),
                x.FlowArea != null ? x.FlowArea.Name : null,
                x.KeyboardInputText,
                x.ShellCommandValue != "" ? x.ShellCommandValue : x.ShellArguments,
                x.ConditionText,
                x.SubFlowId,
                x.FlowAreaId,
                x.FlowPointId);
        }


        // ================================================================
        // Public types
        // ================================================================

        /// <summary><c>LeftOut</c> is how many more there are after the rows.</summary>
        public record FirstRows<T>(int LeftOut, IReadOnlyList<T> Rows);

        public record FlowSummary(int Id, string Name, string Description, bool IsSubFlow, int StepCount, int AreaCount, int PointCount);

        public record FlowDetail(int Id, string Name, string Description, bool IsSubFlow, int StepCount, List<AreaSummary> Areas, List<PointSummary> Points);

        /// <summary>
        /// <c>ParentName</c> null and <c>Type</c> CUSTOM is a region in screen coordinates.
        /// <c>AuthoredDpi</c> 0 means its pixels are never scaled.
        /// </summary>
        public record AreaSummary(int Id, string Name, string Type, string? ParentName, string ScalesWith, int AuthoredDpi, string ProcessName, string TitlePattern, string Monitor, int Width, int Height);

        /// <summary><c>AreaName</c> null is a screen coordinate.</summary>
        public record PointSummary(int Id, string Name, string? AreaName, string OffsetMode, int X, int Y, float RatioX, float RatioY, int AuthoredDpi);

        /// <summary><c>AreaName</c> is where a search looks, or the window a window step acts on.</summary>
        public record StepSummary(int Id, int FlowId, string Name, string Type, string? AreaName, string TypedText, string Command, string ConditionText, int? SubFlowId, int? FlowAreaId, int? FlowPointId);

        /// <summary><c>Branch</c> null is a step at the top, or right inside a loop.</summary>
        public record FlowStepSummary(int Depth, string? Branch, StepSummary Step);

        private sealed record PlacedStep(Core.Models.Database.FlowStep Step, int Depth, string? Branch);

        public record StepDetail(int Id, int FlowId, string Name, string Type, Dictionary<string, object?> Settings, AreaSummary? Area, List<TemplateSummary> Templates);

        public record TemplateSummary(int Id, string Name, float Accuracy, int ClickOffsetX, int ClickOffsetY, int AuthoredFlowAreaWidth, int AuthoredFlowAreaHeight, int AuthoredDpi);

        public record ExecutionSummary(int Id, int FlowId, string FlowName, string Status, DateTime StartedOn, int StepCount, string ErrorMessage);

        public record ExecutionStepSummary(int Sequence, int Depth, string Name, string Type, string Outcome, bool EndedExecution, bool WasHandled, int DurationMilliseconds, string? Value, string? Message, int? ExitCode, float? BestScore, string? ClosestTemplate, float? ClosestTemplateAccuracy);

        public record LastExecutionSteps(int EarlierStepsLeftOut, string? ErroredAtStep, IReadOnlyList<ExecutionStepSummary> Steps);

        private sealed record ExecutionEnd(ExecutionStatusEnum Status, int? ErrorFlowStepId);

        private sealed record ExecutedStep(int Sequence, int Depth, string Name, string Type, StepOutcomeEnum Outcome, int? FlowStepId, int DurationMilliseconds, string? Value, string? Message, int? ExitCode, float? BestScore, int? BestTemplateId);

        private sealed record ClosestTemplate(int Id, string Name, float Accuracy);

        public record StepTypeCount(string Type, int Count);

        public record FlowCheckSummary(int FlowStepId, string Name, string CodeComment, string Type, string? StageName, bool IsFatal, string? FailureMessage);

        public record ExecutionOutcomeCount(string Status, int Count);

        public record SettingSummary(string Key, string Label, string Description, string Value, bool IsChanged);

        public record BotSummary(int Id, string Name, string BotName, int RateLimitSeconds);
    }
}
