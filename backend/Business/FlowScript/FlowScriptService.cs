using Business.Flows.DataService;
using Business.Flows.DataService.DataHandlers;
using Business.FlowScript.Diagnostics;
using Business.FlowScript.Export;
using Business.FlowScript.Files;
using Business.FlowScript.Import;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Helpers;
using Core.Models;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;
using Core.Paths;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Business.FlowScript
{
    /// <summary>
    /// The flow script as the rest of the app uses it, and the only part of it that touches the
    /// database or the data services. The scanner under Import reads text into a flow's rows and
    /// the printer under Export writes them back, and neither touches anything else. The files on
    /// disk are read and written by ScriptFiles under Files.
    ///
    /// An import replaces a flow's rows, never the Flow itself, which stays for its execution history.
    /// A preview goes the way its operation goes - an import's read, an export's printer - so what it
    /// shows is what then happens.
    /// </summary>
    internal sealed class FlowScriptService : IFlowScriptService
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly DataService _dataService;
        private readonly IPathService _pathService;

        public FlowScriptService(IDbContextFactory<AppDbContext> dbContextFactory, DataService dataService, IPathService pathService)
        {
            _dbContextFactory = dbContextFactory;
            _dataService = dataService;
            _pathService = pathService;
        }


        // ================================================================
        // Public methods - import
        // ================================================================

        public async Task<FlowScriptImportResultDto> ImportAsync(string scriptPath, CancellationToken ct = default)
        {
            if (!File.Exists(scriptPath))
            {
                Diagnostic missing = Diagnostic.Error(DiagnosticCodeEnum.FILE_MISSING, 1, 1, $"There is no file at {scriptPath}.");
                return new FlowScriptImportResultDto
                {
                    IsSuccess = false,
                    Errors = DiagnosticMapper.ToDtos([missing], DiagnosticSeverityEnum.ERROR),
                };
            }

            FlowScriptFile file = await ScriptFiles.ReadAsync(scriptPath, ct);

            return await ImportTextAsync(file.Script, file.Templates, ct);
        }

        public async Task<FlowScriptImportResultDto> ImportTextAsync(string script, IReadOnlyDictionary<string, byte[]> templates, CancellationToken ct = default)
        {
            FlowScriptSchema schema = Read(script, templates);
            if (!schema.IsValid)
            {
                return new FlowScriptImportResultDto
                {
                    IsSuccess = false,
                    Errors = DiagnosticMapper.ToDtos(schema.Diagnostics, DiagnosticSeverityEnum.ERROR),
                    Warnings = DiagnosticMapper.ToDtos(schema.Diagnostics, DiagnosticSeverityEnum.WARNING),
                };
            }

            // A sub-flow it does not find leaves its step empty, and a bot is added with no webhook, each as a warning beside the result.
            List<Diagnostic> unlinked = await _dataService.Flow.LinkSubFlowsAsync(schema, ct);
            schema.Diagnostics.AddRange(unlinked);

            List<Diagnostic> botless = await _dataService.DiscordBot.LinkAsync(schema, ct);
            schema.Diagnostics.AddRange(botless);

            // A missing image is reported, and the template is kept without one.
            List<FlowTemplate> pictures = TemplatesOf(schema);
            FlowScriptImportResultDto result = new FlowScriptImportResultDto
            {
                IsSuccess = true,
                FlowName = schema.Flow.Name,
                StepCount = schema.Steps.Count,
                TemplateCount = pictures.Count,
                MissingTemplates = pictures.Where(x => x.TemplateImage == null).Select(x => x.Name).ToList(),
                Warnings = DiagnosticMapper.ToDtos(schema.Diagnostics, DiagnosticSeverityEnum.WARNING),
            };

            // Save to Database.
            ResultDto<(int FlowId, FlowValidationResultDto Validation)> replaced = await _dataService.Flow.ReplaceAsync(schema, ct);
            if (!replaced.IsSuccess)
            {
                Diagnostic taken = Diagnostic.Error(DiagnosticCodeEnum.FLOW_NAME_TAKEN, 1, 1, replaced.ErrorMessage ?? string.Empty);
                return new FlowScriptImportResultDto
                {
                    IsSuccess = false,
                    Errors = DiagnosticMapper.ToDtos([taken], DiagnosticSeverityEnum.ERROR),
                };
            }

            result.FlowId = replaced.Data.FlowId;
            result.Validation = replaced.Data.Validation;

            return result;
        }


        // ================================================================
        // Public methods - export
        // ================================================================

        public async Task<FlowScriptExportResultDto> ExportAsync(int flowId, string? folderPath = null, CancellationToken ct = default)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            FlowScriptSchema schema = await LoadAsync(dbContext, flowId, includeImages: true, ct);
            string script = Printer.Write(schema);

            string folder;
            if (string.IsNullOrWhiteSpace(folderPath))
                folder = _pathService.GetExportDataPath();
            else
                folder = folderPath;

            string scriptPath = Path.Combine(folder, FileNameHelper.Clean(schema.Flow.Name, "flow") + FileNameHelper.SCRIPT_EXTENSION);
            int templateCount = await ScriptFiles.WriteAsync(scriptPath, script, TemplatesOf(schema), ct);

            return new FlowScriptExportResultDto
            {
                ScriptPath = scriptPath,
                TemplateFolderPath = templateCount > 0 ? ScriptFiles.TemplateFolderOf(scriptPath) : string.Empty,
                TemplateCount = templateCount,
                Script = script,
            };
        }

        public async Task<string> RenderAsync(int flowId, CancellationToken ct = default)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            FlowScriptSchema schema = await LoadAsync(dbContext, flowId, includeImages: false, ct);

            return Printer.Write(schema);
        }

        // TODO: Remove
        public async Task<FlowScriptSchema> LoadAsync(int flowId, CancellationToken ct = default)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            return await LoadAsync(dbContext, flowId, includeImages: true, ct);
        }

        public List<FlowScriptFileDto> ListScripts(string folderPath)
        {
            return ScriptFiles.List(folderPath);
        }


        // ================================================================
        // Public methods - text
        // ================================================================

        public FlowScriptSchema Read(string script)
        {
            return Scanner.Read(script);
        }

        public FlowScriptSchema Read(string script, IReadOnlyDictionary<string, byte[]> templates)
        {
            FlowScriptSchema schema = Scanner.Read(script);

            foreach (FlowTemplate template in TemplatesOf(schema))
            {
                templates.TryGetValue(template.Name, out byte[]? image);
                template.TemplateImage = image;
            }

            return schema;
        }

        public string Write(FlowScriptSchema schema)
        {
            return Printer.Write(schema);
        }


        // ================================================================
        // Public methods - previews
        // ================================================================

        public async Task<FlowScriptPreviewDto> PreviewImportAsync(string scriptPath, CancellationToken ct = default)
        {
            FlowScriptPreviewDto preview = new FlowScriptPreviewDto { ScriptPath = scriptPath };

            if (!File.Exists(scriptPath))
            {
                Diagnostic missing = Diagnostic.Error(DiagnosticCodeEnum.FILE_MISSING, 1, 1, $"There is no file at {scriptPath}.");
                preview.Errors = DiagnosticMapper.ToDtos([missing], DiagnosticSeverityEnum.ERROR);
                return preview;
            }

            FlowScriptFile file = await ScriptFiles.ReadAsync(scriptPath, ct);
            FlowScriptSchema schema = Scanner.Read(file.Script);

            // The sub-flows and bots the import would not find are warned about before it, not after.
            List<Diagnostic> unlinked = await _dataService.Flow.LinkSubFlowsAsync(schema, ct);
            schema.Diagnostics.AddRange(unlinked);

            List<Diagnostic> botless = await _dataService.DiscordBot.LinkAsync(schema, ct);
            schema.Diagnostics.AddRange(botless);

            preview.Script = file.Script;
            preview.TemplateFolderPath = file.TemplateFolderPath;
            preview.Errors = DiagnosticMapper.ToDtos(schema.Diagnostics, DiagnosticSeverityEnum.ERROR);
            preview.Warnings = DiagnosticMapper.ToDtos(schema.Diagnostics, DiagnosticSeverityEnum.WARNING);

            preview.FlowName = schema.Flow.Name;
            preview.PublicId = schema.Flow.PublicId;
            preview.Description = schema.Flow.Description;
            preview.StepCount = schema.Steps.Count(x => x.FlowStepType != FlowStepTypeEnum.SUCCESS && x.FlowStepType != FlowStepTypeEnum.FAILURE);
            preview.Inputs = schema.Inputs.Select(x => 
                new FlowScriptInputDto
                {
                    Name = x.Name,
                    DefaultValue = x.DefaultValue,
                    IsSecret = x.IsSecret,
                })
                .ToList();

            preview.TemplateNames = schema.Steps
                .SelectMany(x => x.FlowStepTemplates)
                .Select(x => x.FlowTemplate.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            preview.MissingTemplates = preview.TemplateNames.Where(x => !file.Templates.ContainsKey(x)).ToList();

            // A file that did not get as far as its name and Id meets no flow.
            if (preview.FlowName.Length == 0 || preview.PublicId == Guid.Empty)
                return preview;

            preview.Target = await _dataService.Flow.GetImportTargetAsync(preview.PublicId, preview.FlowName, ct);
            if (preview.Target.FlowId != null)
                preview.ReplacedScript = await RenderAsync(preview.Target.FlowId.Value, ct);

            return preview;
        }

        public async Task<FlowStepScriptLineDto> PreviewStepLineAsync(FlowStep step, CancellationToken ct = default)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            step.FlowArea = await FindAsync(dbContext.FlowAreas, step.FlowAreaId, ct);
            step.FlowPoint = await FindAsync(dbContext.FlowPoints, step.FlowPointId, ct);
            step.FlowPointEnd = await FindAsync(dbContext.FlowPoints, step.FlowPointEndId, ct);
            step.FlowStepReference = await FindAsync(dbContext.FlowSteps, step.FlowStepReferenceId, ct);
            step.FlowStepReferenceEnd = await FindAsync(dbContext.FlowSteps, step.FlowStepReferenceEndId, ct);
            step.SubFlow = await FindAsync(dbContext.Flows, step.SubFlowId, ct);

            SubFlowReference? subFlow = null;
            if (step.SubFlow != null)
                subFlow = new SubFlowReference { Name = step.SubFlow.Name, PublicId = step.SubFlow.PublicId };

            DiscordBot? bot = await FindAsync(dbContext.DiscordBots, step.DiscordBotId, ct);
            DiscordBotReference? discordBot = null;
            if (bot != null)
                discordBot = new DiscordBotReference { Name = bot.Name };

            // A step named by its settings shows the name it will get.
            string name = step.Name;
            if (FlowStepNameHelper.IsNamedBySettings(step.FlowStepType))
                name = FlowStepNameHelper.NameOf(step);

            return new FlowStepScriptLineDto
            {
                Script = Printer.WriteStep(step, subFlow, discordBot),
                Name = name,
                AreaName = step.FlowArea?.Name,
                PointName = step.FlowPoint?.Name,
                PointEndName = step.FlowPointEnd?.Name,
                ReferenceName = step.FlowStepReference?.Name,
                ReferenceEndName = step.FlowStepReferenceEnd?.Name,
                SubFlowName = step.SubFlow?.Name,
            };
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static List<FlowTemplate> TemplatesOf(FlowScriptSchema schema)
        {
            return schema.Steps.SelectMany(x => x.FlowStepTemplates).Select(x => x.FlowTemplate).Distinct().ToList();
        }

        private static async Task<FlowScriptSchema> LoadAsync(AppDbContext dbContext, int flowId, bool includeImages, CancellationToken ct)
        {
            Flow flow = await dbContext.Flows.FirstOrDefaultAsync(x => x.Id == flowId, ct)
                ?? throw new InvalidOperationException($"There is no flow {flowId} to export.");

            FlowScriptSchema schema = new FlowScriptSchema() { Flow = flow };
            schema.Areas.AddRange(await dbContext.FlowAreas.Where(x => x.FlowId == flowId).ToListAsync(ct));
            schema.Points.AddRange(await dbContext.FlowPoints.Where(x => x.FlowId == flowId).ToListAsync(ct));
            // Without a secret's value: what is exported goes to files and to models.
            schema.Inputs.AddRange(await dbContext.FlowInputs
                .AsNoTracking()
                .Where(x => x.FlowId == flowId)
                .Select(x => new FlowInput
                {
                    Id = x.Id,
                    Name = x.Name,
                    DefaultValue = x.DefaultValue,
                    IsSecret = x.IsSecret,
                    OrderNumber = x.OrderNumber,
                    FlowId = x.FlowId,
                    CreatedOn = x.CreatedOn,
                })
                .ToListAsync(ct));
            schema.Steps.AddRange(await dbContext.FlowSteps.Where(x => x.RootId == flowId).ToListAsync(ct));

            // Their pixels are megabytes, so only when asked for. Not tracked, so linked to their steps
            // here, each picture once however many steps search for it.
            List<FlowTemplate> pictures = await dbContext.FlowTemplates.AsNoTracking()
                .Where(x => x.FlowStepTemplates.Any(y => y.FlowStep.RootId == flowId))
                .Select(x => new FlowTemplate
                {
                    Id = x.Id,
                    Name = x.Name,
                    ClickOffsetX = x.ClickOffsetX,
                    ClickOffsetY = x.ClickOffsetY,
                    AuthoredFlowAreaWidth = x.AuthoredFlowAreaWidth,
                    AuthoredFlowAreaHeight = x.AuthoredFlowAreaHeight,
                    AuthoredDpi = x.AuthoredDpi,
                    TemplateImage = includeImages ? x.TemplateImage : null,
                })
                .ToListAsync(ct);

            Dictionary<int, FlowTemplate> pictureById = pictures.ToDictionary(x => x.Id);

            List<FlowStepTemplate> templates = await dbContext.FlowStepTemplates.AsNoTracking()
                .Where(x => x.FlowStep.RootId == flowId)
                .OrderBy(x => x.FlowStepId).ThenBy(x => x.OrderNumber).ThenBy(x => x.Id)
                .Select(x => new FlowStepTemplate
                {
                    Id = x.Id,
                    FlowStepId = x.FlowStepId,
                    FlowTemplateId = x.FlowTemplateId,
                    OrderNumber = x.OrderNumber,
                    Accuracy = x.Accuracy,
                })
                .ToListAsync(ct);

            foreach (FlowStepTemplate template in templates)
                template.FlowTemplate = pictureById[template.FlowTemplateId];

            foreach (FlowStep step in schema.Steps)
                step.FlowStepTemplates = templates.Where(x => x.FlowStepId == step.Id).ToList();

            await AddSubFlowsAsync(dbContext, schema, ct);
            await DiscordBotDataService.NameAsync(dbContext, schema, ct);

            return schema;
        }

        // A sub-flow step names the flow it calls by name, for the reader, and by Id, which is what
        // finds it on another machine or branch.
        private static async Task AddSubFlowsAsync(AppDbContext dbContext, FlowScriptSchema schema, CancellationToken ct)
        {
            List<int> subFlowIds = schema.Steps
                .Where(x => x.SubFlowId != null)
                .Select(x => x.SubFlowId!.Value)
                .Distinct()
                .ToList();

            Dictionary<int, SubFlowReference> subFlows = await dbContext.Flows.AsNoTracking()
                .Where(x => subFlowIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => new SubFlowReference { Name = x.Name, PublicId = x.PublicId }, ct);

            foreach (FlowStep step in schema.Steps.Where(x => x.SubFlowId != null))
            {
                if (subFlows.TryGetValue(step.SubFlowId!.Value, out SubFlowReference? subFlow))
                    schema.SubFlows[step] = subFlow;
            }
        }

        private static async Task<T?> FindAsync<T>(DbSet<T> rows, int? id, CancellationToken ct) where T : BaseDbModel
        {
            if (id == null)
                return null;

            return await rows.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        }
    }
}
