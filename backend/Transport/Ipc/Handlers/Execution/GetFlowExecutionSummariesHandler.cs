using Core.Enums;
using Core.Models.Dtos;
using Core.Models.Dtos.Database;

using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Transport.Ipc.Handlers.Execution
{
    /// <summary>
    /// Every flow with the shape of its execution history, for the executions list.
    ///
    /// Flows never executed are included: "never executed" is an answer, and leaving them out would
    /// make the list disagree with the flows page about how many flows exist.
    /// </summary>
    internal class GetFlowExecutionSummariesHandler
    {
        // Read once and grouped in memory rather than a query per flow. Executions are only deleted
        // by hand, so this is also what stops a year of history being loaded to draw ten bars.
        private const int MAX_EXECUTIONS = 500;
        private const int RECENT_OUTCOMES = 10;

        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

        public GetFlowExecutionSummariesHandler(IDbContextFactory<AppDbContext> dbContextFactory)
        {
            _dbContextFactory = dbContextFactory;
        }

        public async Task<ResultDto<List<FlowExecutionSummaryDto>>> HandleAsync(CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            List<FlowRow> flows = await dbContext.Flows
                .AsNoTracking()
                .Where(x => !x.IsHidden)
                .OrderBy(x => x.Name)
                .Select(x => new FlowRow(x.Id, x.Name, x.IsSubFlow))
                .ToListAsync(ct);

            List<ExecutionRow> executions = await dbContext.Executions
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .OrderByDescending(x => x.Id)
                .Take(MAX_EXECUTIONS)
                .Select(x => new ExecutionRow(x.FlowId, x.Status, x.CreatedOn))
                .ToListAsync(ct);

            List<FlowExecutionSummaryDto> summaries = new List<FlowExecutionSummaryDto>();

            foreach (FlowRow flow in flows)
            {
                // Newest first, which is how they arrived.
                List<ExecutionRow> flowExecutions = executions.Where(x => x.FlowId == flow.Id).ToList();

                FlowExecutionSummaryDto summary = new FlowExecutionSummaryDto
                {
                    FlowId = flow.Id,
                    FlowName = flow.Name,
                    IsSubFlow = flow.IsSubFlow,
                    ExecutionCount = flowExecutions.Count,
                    CompletedCount = flowExecutions.Count(x => x.Status == ExecutionStatusEnum.COMPLETED),
                    FailedCount = flowExecutions.Count(x => x.Status == ExecutionStatusEnum.FAILED || x.Status == ExecutionStatusEnum.ERRORED),
                    RecentOutcomes = flowExecutions
                        .Take(RECENT_OUTCOMES)
                        .Select(x => x.Status)
                        .Reverse()
                        .ToList(),
                };

                if (flowExecutions.Count > 0)
                {
                    summary.LastExecutedOn = flowExecutions[0].CreatedOn;
                    summary.LastStatus = flowExecutions[0].Status;
                }

                summaries.Add(summary);
            }

            return ResultDto<List<FlowExecutionSummaryDto>>.Success(summaries);
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed record FlowRow(int Id, string Name, bool IsSubFlow);

        private sealed record ExecutionRow(int FlowId, ExecutionStatusEnum Status, DateTime CreatedOn);
    }
}
