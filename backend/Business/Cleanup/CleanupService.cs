using Business.Cleanup.Cleaners;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Ports;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Business.Cleanup
{
    /// <summary>
    /// Done in the background, in chunks, each its own short write: a save, or an execution writing
    /// its history, waits for one chunk rather than for the whole cleanup, and reads never wait.
    /// Closing the app part way loses nothing, since what is done is done and Home shows the rest.
    /// </summary>
    internal sealed class CleanupService : ICleanupService, IAsyncDisposable
    {
        private const long WORTH_CLEANING_BYTES = 50L * 1024 * 1024; // 50 Mb

        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly ExecutionCleaner _executionCleaner;
        private readonly FlowCleaner _flowCleaner;
        private readonly DatabaseFileCleaner _databaseFileCleaner;
        private readonly CleanupProgress _progress;
        private readonly ILogger<CleanupService> _logger;

        private readonly Lock _lockObj = new Lock();
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();
        private Task _completion = Task.CompletedTask;
        private bool _disposed;

        public CleanupService(
            IDbContextFactory<AppDbContext> dbContextFactory,
            ExecutionCleaner executionCleaner,
            FlowCleaner flowCleaner,
            DatabaseFileCleaner databaseFileCleaner,
            IIpcBroadcastService broadcast,
            TimeProvider timeProvider,
            ILogger<CleanupService> logger)
        {
            _dbContextFactory = dbContextFactory;
            _executionCleaner = executionCleaner;
            _flowCleaner = flowCleaner;
            _databaseFileCleaner = databaseFileCleaner;
            _progress = new CleanupProgress(broadcast, timeProvider);
            _logger = logger;
        }

        /// <summary>The cleanup going now, or the last one. Never faults.</summary>
        public Task Completion
        {
            get { return _completion; }
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary> See if any cleanup is needed. </summary>
        public async Task<CleanupStatusDto> GetStatusAsync(CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            // Gather executions to delete.
            IQueryable<Execution> deleted = dbContext.Executions.Where(x => x.IsDeleted);
            List<string?> folders = await deleted.Select(x => x.ScreenshotFolderName).ToListAsync(ct);

            // Gather flows to delete.
            int flowCount = await dbContext.Flows.CountAsync(x => x.IsDeleted, ct);

            // Gather flow steps to delete.
            long deletedSteps = await dbContext.ExecutionSteps.LongCountAsync(x => deleted.Select(execution => execution.Id).Contains(x.ExecutionId), ct);
            long allSteps = await dbContext.ExecutionSteps.LongCountAsync(ct);

            // Gather database info.
            long pageSize = await AppDbContextInitialize.PageSizeAsync(dbContext, ct);
            long usedBytes = await AppDbContextInitialize.PageCountAsync(dbContext, ct) * pageSize;

            // Free pages stay in the file when incremental vacuum could never be switched on.
            long canFreeBytes = 0;
            if (await AppDbContextInitialize.IsIncrementalVacuumEnabledAsync(dbContext, ct))
                canFreeBytes = await AppDbContextInitialize.FreePageCountAsync(dbContext, ct) * pageSize;

            // The steps are most of the file, so their share of the rest is near enough.
            long stepBytes = 0;
            if (allSteps > 0)
                stepBytes = (long)((double)(usedBytes - canFreeBytes) * deletedSteps / allSteps);

            long bytes = stepBytes + canFreeBytes + folders.Sum(x => _executionCleaner.FolderBytes(x));

            return new CleanupStatusDto
            {
                ExecutionCount = folders.Count,
                FlowCount = flowCount,
                Bytes = bytes,
                IsWorthCleaning = bytes >= WORTH_CLEANING_BYTES,
                Progress = _progress.Current,
            };
        }

        public bool Start()
        {
            lock (_lockObj)
            {
                if (_disposed || !_completion.IsCompleted)
                    return false;

                CancellationToken ct = _closing.Token;

                // Never throws: nothing awaits it but closing.
                _completion = Task.Run(async () =>
                {
                    CleanupStageEnum stage = CleanupStageEnum.EXECUTIONS;
                    string error = string.Empty;

                    try
                    {
                        await _executionCleaner.CleanAsync(_progress, ct);

                        stage = CleanupStageEnum.FLOWS;
                        await _flowCleaner.CleanAsync(_progress, ct);

                        stage = CleanupStageEnum.SPACE;
                        await _databaseFileCleaner.CleanAsync(_progress, ct);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        return; // The app is closing.
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "The cleanup stopped part way, at {Stage}.", stage);
                        error = ex.Message;
                    }

                    await _progress.EndAsync(stage, error);
                }, CancellationToken.None);

                return true;
            }
        }

        // Stops between two chunks, as the app closes.
        public async ValueTask DisposeAsync()
        {
            Task cleaning;
            lock (_lockObj)
            {
                if (_disposed)
                    return;

                _disposed = true;
                cleaning = _completion;
            }

            await _closing.CancelAsync();
            await cleaning;

            _closing.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
