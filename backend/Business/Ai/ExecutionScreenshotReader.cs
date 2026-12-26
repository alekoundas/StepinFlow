using Business.Ai.AiModels;
using Business.Ai.Providers;
using Core.Enums;
using Core.Models.Business;
using Core.Paths;
using Core.Ports;

using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;


namespace Business.Ai
{
    /// <summary>
    /// The pictures from an execution that are worth showing a model.
    ///
    /// Three kinds, and the comparison between them is the whole point: the template images the
    /// failing step was hunting for, the screen just before it, and the screen at it. The two
    /// screenshots alone say whether anything changed; the template image says whether the thing was
    /// ever there to find. A score of 0.38 tells you it is not a threshold problem - only the
    /// template image beside the screen says why.
    /// </summary>
    internal class ExecutionScreenshotReader : IExecutionScreenshotReader
    {
        // What a vision model is given, not what was captured. OpenClaw settled on the same number
        // for the same reason: past this the extra pixels cost tokens and time without being read.
        private const int _maxEdge = 1200;
        private const int _quality = 70;

        // Four pictures is already a lot to hand a small model on a cpu, and the fifth adds less
        // than it costs.
        private const int _maxTemplateImages = 2;

        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly IAiProviderService _providerService;
        private readonly IAiModelService _modelService;
        private readonly IImageCodecService _imageCodecService;
        private readonly IPathService _pathService;
        private readonly ILogger<ExecutionScreenshotReader> _logger;

        public ExecutionScreenshotReader(
            IDbContextFactory<AppDbContext> dbContextFactory,
            IAiProviderService providerService,
            IAiModelService modelService,
            IImageCodecService imageCodecService,
            IPathService pathService,
            ILogger<ExecutionScreenshotReader> logger)
        {
            _dbContextFactory = dbContextFactory;
            _providerService = providerService;
            _modelService = modelService;
            _imageCodecService = imageCodecService;
            _pathService = pathService;
            _logger = logger;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public async Task<IReadOnlyList<AiImage>> GetForExecutionAsync(int executionId, CancellationToken ct = default)
        {
            if (!await IsAllowedAsync(ct))
                return [];

            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            ExecutionFolder? folder = await dbContext.Executions
                .AsNoTracking()
                .Where(x => x.Id == executionId && !x.IsDeleted)
                .Select(x => new ExecutionFolder(x.ScreenshotFolderName, x.Status, x.ErrorFlowStepId))
                .FirstOrDefaultAsync(ct);

            if (string.IsNullOrEmpty(folder?.FolderName))
                return [];

            List<StepScreenshot> screenshots = await dbContext.ExecutionSteps
                .AsNoTracking()
                .Where(x => x.ExecutionId == executionId && x.ScreenshotFileName != null)
                .OrderBy(x => x.Sequence)
                .Select(x => new StepScreenshot(x.Sequence, x.Name, x.FlowStepId, x.Outcome, x.ScreenshotFileName!))
                .ToListAsync(ct);

            if (screenshots.Count == 0)
                return [];

            // The last one that failed, or of a failed test the check that ended it. An execution that
            // went fine still kept screenshots worth looking at, so the last one stands in. It does
            // for one that ended with an error too: the step that raised it left no screenshot, and
            // the last one is the closest to it.
            int index = screenshots.FindLastIndex(x => x.Outcome == StepOutcomeEnum.FAILURE
                && (folder.ErrorFlowStepId == null || x.FlowStepId == folder.ErrorFlowStepId));
            if (index < 0 || folder.Status == ExecutionStatusEnum.ERRORED)
                index = screenshots.Count - 1;

            List<AiImage> images = new List<AiImage>();

            // What it was looking for comes first: everything after it is read against it.
            images.AddRange(await GetTemplateImagesAsync(dbContext, screenshots[index].FlowStepId, ct));

            // Then the screenshots, oldest first, so "before" and "after" read in the order they
            // happened.
            if (index > 0)
                AddScreenshot(images, folder.FolderName, screenshots[index - 1].ScreenshotFileName, EarlierLabel(screenshots[index - 1], screenshots[index]), $"Earlier screen \"{screenshots[index - 1].Name}\"");

            AddScreenshot(images, folder.FolderName, screenshots[index].ScreenshotFileName, ShownLabel(screenshots[index]), $"Screen at \"{screenshots[index].Name}\"");

            return images;
        }

        public async Task<bool> IsAllowedAsync(CancellationToken ct = default)
        {
            if (!await _modelService.SupportsVisionAsync(ct))
                return false;

            // The same rule the screen text follows: local is always fine, cloud only if asked for.
            return await _providerService.CanSendScreenDataAsync(ct);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The template images the failing step was hunting for, in the order it looked for them.
        private async Task<IReadOnlyList<AiImage>> GetTemplateImagesAsync(AppDbContext dbContext, int? flowStepId, CancellationToken ct)
        {
            if (flowStepId == null)
                return [];

            List<StepTemplateImage> templateImages = await dbContext.FlowStepTemplates
                .AsNoTracking()
                .Where(x => x.FlowStepId == flowStepId && x.FlowTemplate.TemplateImage != null)
                .OrderBy(x => x.OrderNumber)
                .Take(_maxTemplateImages)
                .Select(x => new StepTemplateImage(x.FlowTemplate.Name, x.FlowTemplate.TemplateImage!))
                .ToListAsync(ct);

            List<AiImage> images = new List<AiImage>();

            foreach (StepTemplateImage templateImage in templateImages)
            {
                byte[]? flattened = _imageCodecService.FlattenErasedPixels(templateImage.TemplateImage);
                if (flattened == null)
                    continue;

                images.Add(new AiImage
                {
                    Label = $"The template image it was searching for, \"{templateImage.Name}\". Anything erased from it shows as white and was not part of the search.",
                    Name = $"Template \"{templateImage.Name}\"",
                    Bytes = flattened,
                    MediaType = "image/png",
                });
            }

            return images;
        }

        // Only the steps that captured anything are in the list, so the one before the failure in it
        // is not the step before the failure in the execution - the screenshot limit can leave
        // dozens of steps and a whole sub-flow between the two. Calling that "just before" invites
        // the one reading two distant pictures cannot support: that nothing happened in between, so
        // the flow was waiting on something.
        private static string EarlierLabel(StepScreenshot earlier, StepScreenshot shown)
        {
            int stepsApart = shown.Sequence - earlier.Sequence;

            string shownAs = "the last screen";
            if (shown.Outcome == StepOutcomeEnum.FAILURE)
                shownAs = "the step that failed";

            if (stepsApart == 1)
                return $"The screen just BEFORE {shownAs}. Nothing executed in between these two.";

            return $"The screen at an earlier step, \"{earlier.Name}\", {stepsApart} steps before {shownAs}. Steps executed in between that captured nothing, so what changed between this and the next picture does not say what caused it.";
        }

        private static string ShownLabel(StepScreenshot shown)
        {
            if (shown.Outcome == StepOutcomeEnum.FAILURE)
                return $"The screen AT the step that failed, \"{shown.Name}\". This is what the search actually looked at.";

            return $"The last screen the execution kept, at the step \"{shown.Name}\". That step did not fail.";
        }

        private void AddScreenshot(List<AiImage> images, string folderName, string fileName, string label, string name)
        {
            byte[]? bytes = Read(folderName, fileName);
            if (bytes == null)
                return;

            images.Add(new AiImage { Label = label, Name = name, Bytes = bytes });
        }


        // A missing file is not an error. 
        private byte[]? Read(string folderName, string fileName)
        {
            try
            {
                string? path = _pathService.GetExecutionScreenshotPath(folderName, fileName);
                if (path == null || !File.Exists(path))
                    return null;

                return _imageCodecService.Downscale(File.ReadAllBytes(path), _maxEdge, _quality);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not read the screenshot {FileName}.", fileName);

                return null;
            }
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed record ExecutionFolder(string? FolderName, ExecutionStatusEnum Status, int? ErrorFlowStepId);
        private sealed record StepScreenshot(int Sequence, string Name, int? FlowStepId, StepOutcomeEnum Outcome, string ScreenshotFileName);
        private sealed record StepTemplateImage(string Name, byte[] TemplateImage);
    }
}
