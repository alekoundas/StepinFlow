using Business.Engine.History;
using Core.Models.Dtos;
using Core.Paths;

using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// One screenshot, base64 for the page to draw: from memory while its execution is going and it
    /// is one of the last ones kept, otherwise off disk. The path is built here from the
    /// execution's folder and the step's file, so nothing the renderer sends decides what is read.
    /// </summary>
    internal class GetExecutionStepScreenshotHandler
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly IExecutionHistoryService _history;
        private readonly IPathService _pathService;

        public GetExecutionStepScreenshotHandler(IDbContextFactory<AppDbContext> dbContextFactory, IExecutionHistoryService history, IPathService pathService)
        {
            _dbContextFactory = dbContextFactory;
            _history = history;
            _pathService = pathService;
        }

        public async Task<ResultDto<string?>> HandleAsync(int executionStepId, CancellationToken ct)
        {
            byte[]? kept = _history.GetKeptScreenshot(executionStepId);
            if (kept != null)
                return ResultDto<string?>.Success(Convert.ToBase64String(kept));

            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            ScreenshotLocation? location = await dbContext.ExecutionSteps
                .AsNoTracking()
                .Where(x => x.Id == executionStepId && !x.Execution.IsDeleted)
                .Select(x => new ScreenshotLocation(x.Execution.ScreenshotFolderName, x.ScreenshotFileName))
                .FirstOrDefaultAsync(ct);

            string? file = _pathService.GetExecutionScreenshotPath(location?.FolderName, location?.FileName);

            // An execution whose folder has been cleared out is not an error - the step still says it kept
            // one, and the page says it is gone.
            if (file == null || !File.Exists(file))
                return ResultDto<string?>.Success(null);

            return ResultDto<string?>.Success(Convert.ToBase64String(await File.ReadAllBytesAsync(file, ct)));
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed record ScreenshotLocation(string? FolderName, string? FileName);
    }
}
