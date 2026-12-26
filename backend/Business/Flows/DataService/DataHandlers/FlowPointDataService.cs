using Business.Flows.FlowValidationService;
using Business.Repository;
using Core.Helpers;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Business.Flows.DataService.DataHandlers
{
    /// <summary>
    /// Every change to a flow's points.
    /// </summary>
    public sealed class FlowPointDataService : BaseDataService
    {
        private readonly FlowChangeQueue _flowChangeQueue;

        public FlowPointDataService(IDbContextFactory<AppDbContext> dbContextFactory, IFlowValidationService flowValidationService, FlowChangeQueue flowChangeQueue)
            : base(dbContextFactory, flowValidationService)
        {
            _flowChangeQueue = flowChangeQueue;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public async Task<ResultDto<int>> CreateAsync(FlowPoint point, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);

            if (!await dbContext.Flows.AnyAsync(x => x.Id == point.FlowId && !x.IsDeleted, ct))
                return ResultDto<int>.Failure("The flow to save into no longer exists.");

            point.Id = 0;
            point.Name = FlowNameHelper.MakeUnique(point.Name, await TakenNamesAsync(dbContext, point.FlowId, ct));

            dbContext.FlowPoints.Add(point);
            await dbContext.SaveChangesAsync(ct);
            _flowChangeQueue.Changed(point.FlowId);

            return ResultDto<int>.Success(point.Id);
        }

        public async Task<ResultDto<FlowPoint>> UpdateAsync(FlowPointDto dto, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);

            FlowPoint? point = await dbContext.FlowPoints.FirstOrDefaultAsync(x => x.Id == dto.Id, ct);
            if (point == null)
                return ResultDto<FlowPoint>.Failure("Entity doesnt exist in the Database!");

            dbContext.Entry(point).CurrentValues.SetValues(dto);
            await dbContext.SaveChangesAsync(ct);
            _flowChangeQueue.Changed(point.FlowId);

            return ResultDto<FlowPoint>.Success(point);
        }

        public async Task<ResultDto<bool>> DeleteAsync(int id, CancellationToken ct)
        {
            await using AppDbContext dbContext = await DbContextFactory.CreateDbContextAsync(ct);

            int? flowId = await dbContext.FlowPoints.Where(x => x.Id == id).Select(x => (int?)x.FlowId).FirstOrDefaultAsync(ct);

            int count = await dbContext.FlowPoints.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
            if (count <= 0 || flowId == null)
                return ResultDto<bool>.Failure("Entity doesnt exist in the Database!");

            _flowChangeQueue.Changed(flowId.Value);

            return ResultDto<bool>.Success(true);
        }

        /// <summary>Points read from a script, linked to the areas they sit in.</summary>
        public static void Add(AppDbContext dbContext, Flow flow, IReadOnlyList<FlowPoint> points)
        {
            foreach (FlowPoint point in points)
                point.FlowId = flow.Id;

            dbContext.FlowPoints.AddRange(points);
        }
    }
}
