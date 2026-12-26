using Core.Enums;
using Core.Models.Database;
using Core.Paths;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Business.Cleanup.Cleaners
{
    internal sealed class ExecutionCleaner
    {
        private const int ROWS_A_CHUNK = 5000;

        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly IPathService _pathService;
        private readonly ILogger<ExecutionCleaner> _logger;

        public ExecutionCleaner(IDbContextFactory<AppDbContext> dbContextFactory, IPathService pathService, ILogger<ExecutionCleaner> logger)
        {
            _dbContextFactory = dbContextFactory;
            _pathService = pathService;
            _logger = logger;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary> Removes deleted executions and their associated execution steps and screenshot folders. </summary>
        public async Task CleanAsync(CleanupProgress progress, CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            // Gather executions to be deleted along with the folder name in the disk.
            IQueryable<Execution> deleted = dbContext.Executions.Where(x => x.IsDeleted);
            List<DeletedExecution> executions = await deleted.Select(x => new DeletedExecution(x.Id, x.ScreenshotFolderName)).ToListAsync(ct);
            long total = await dbContext.ExecutionSteps.LongCountAsync(x => deleted.Select(execution => execution.Id).Contains(x.ExecutionId), ct);

            long done = 0;
            await progress.BeginAsync(CleanupStageEnum.EXECUTIONS, total);

            foreach (DeletedExecution execution in executions)
            {
                // Delete ExecutionSteps in chunks.
                int chunk = ROWS_A_CHUNK;
                while (chunk == ROWS_A_CHUNK)
                {
                    chunk = await dbContext.ExecutionSteps
                        .Where(x => x.ExecutionId == execution.Id)
                        .OrderBy(x => x.Id)
                        .Take(ROWS_A_CHUNK)
                        .ExecuteDeleteAsync(ct);

                    done += chunk;
                    await progress.ReportAsync(CleanupStageEnum.EXECUTIONS, done, total);
                }

                // Delete folder from disc.
                DeleteFolder(execution.ScreenshotFolderName);

                // Delete Execution row.
                await dbContext.Executions.Where(x => x.Id == execution.Id).ExecuteDeleteAsync(ct);
            }
        }

        /// <summary> What an execution's screenshots take on disk. 0 when not exists. </summary>
        public long FolderBytes(string? folderName)
        {
            string? folder = _pathService.GetExecutionFolderPath(folderName);
            if (folder == null || !Directory.Exists(folder))
                return 0;

            try
            {
                return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Sum(x => new FileInfo(x).Length);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return 0;
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void DeleteFolder(string? folderName)
        {
            string? folder = _pathService.GetExecutionFolderPath(folderName);
            if (folder == null || !Directory.Exists(folder))
                return;

            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Could not delete the screenshots folder {Folder}.", folder);
            }
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed record DeletedExecution(int Id, string? ScreenshotFolderName);
    }
}
