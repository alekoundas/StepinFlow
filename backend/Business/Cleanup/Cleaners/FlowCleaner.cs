using Core.Enums;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Business.Cleanup.Cleaners
{
    /// <summary>
    /// Takes the deleted flows and removes them from the database file.
    /// First clear FlowStep relation to ExecutionStep because deleting a step that run for weeks
    /// could cause the "DeleteBehavior.SetNull" to update milions of rows.
    /// </summary>
    internal sealed class FlowCleaner
    {
        private const int ROWS_A_CHUNK = 5000;

        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

        public FlowCleaner(IDbContextFactory<AppDbContext> dbContextFactory)
        {
            _dbContextFactory = dbContextFactory;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>
        /// 
        /// </summary>
        public async Task CleanAsync(CleanupProgress progress, CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            // Gather deleted flows.
            List<int> flowIds = await dbContext.Flows.Where(x => x.IsDeleted).Select(x => x.Id).ToListAsync(ct);
            await progress.BeginAsync(CleanupStageEnum.FLOWS, flowIds.Count);

            for (int i = 0; i < flowIds.Count; i++)
            {
                // Gather FlowStep ids.
                int flowId = flowIds[i];
                IQueryable<int> stepIds = dbContext.FlowSteps.Where(x => x.RootId == flowId).Select(x => x.Id);

                // Batch update ExecutionSteps to clear the FlowStepId.
                int chunk = ROWS_A_CHUNK;
                while (chunk == ROWS_A_CHUNK)
                {
                    chunk = await dbContext.ExecutionSteps
                        .Where(x => x.FlowStepId != null && stepIds.Contains(x.FlowStepId.Value))
                        .OrderBy(x => x.Id)
                        .Take(ROWS_A_CHUNK)
                        .ExecuteUpdateAsync(x => x.SetProperty(step => step.FlowStepId, (int?)null), ct);
                }

                // Its steps, areas, points, inputs and template images go with it.
                await dbContext.Flows.Where(x => x.Id == flowId && x.IsDeleted).ExecuteDeleteAsync(ct);
                await progress.ReportAsync(CleanupStageEnum.FLOWS, i + 1, flowIds.Count);
            }
        }
    }
}
