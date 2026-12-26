using Core.Enums;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Business.Cleanup.Cleaners
{
    /// <summary>
    /// Hands the space the delete operations freed back to the disk, a chunk of pages at a time, then empties the -wal file into the database file.
    /// </summary>
    internal sealed class DatabaseFileCleaner
    {
        private const int PAGES_A_CHUNK = 2000;

        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly ILogger<DatabaseFileCleaner> _logger;

        public DatabaseFileCleaner(IDbContextFactory<AppDbContext> dbContextFactory, ILogger<DatabaseFileCleaner> logger)
        {
            _dbContextFactory = dbContextFactory;
            _logger = logger;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>
        /// Reduces the database file size on the disk by removing free pages. 
        /// Also applies -wal changes to database file.
        /// </summary>
        public async Task CleanAsync(CleanupProgress progress, CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            long total = await AppDbContextInitialize.FreePageCountAsync(dbContext, ct);
            long left = total;
            await progress.BeginAsync(CleanupStageEnum.SPACE, total);

            while (left > 0)
            {
                await AppDbContextInitialize.ReclaimFreePagesAsync(dbContext, PAGES_A_CHUNK, ct);

                long now = await AppDbContextInitialize.FreePageCountAsync(dbContext, ct);
                if (now >= left)
                    break;

                left = now;
                await progress.ReportAsync(CleanupStageEnum.SPACE, total - left, total);
            }

            if (!await AppDbContextInitialize.EmptyWALAsync(dbContext, ct))
                _logger.LogWarning("The -wal file was not emptied: the database stayed busy for 30 seconds.");
        }
    }
}
