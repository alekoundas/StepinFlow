using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Transport.Ipc.Handlers
{
    internal class GetFlowTreeNodeHandler
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

        public GetFlowTreeNodeHandler(IDbContextFactory<AppDbContext> dbContextFactory)
        {
            _dbContextFactory = dbContextFactory;
        }

        public async Task<ResultDto<IEnumerable<TreeNodeDto>>> HandleAsync(int id, CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);
            List<TreeNodeDto> children = await dbContext.Flows
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new TreeNodeDto
                {
                    EntityId = x.Id,
                    Droppable = true,
                    Draggable = false,
                    Selectable = true,
                    Leaf = false,

                    Name = x.Name,
                    flowStepType = null,
                    OrderNumber = 0,
                    IsFlow = true,
                    IsNew = false,

                    ParentFlowId = null,
                    ParentFlowStepId = null,
                })
                .ToListAsync(ct);

            foreach (TreeNodeDto child in children)
                child.Key = TreeNodeDto.BuildKey(child.EntityId, isFlow: true);

            return ResultDto<IEnumerable<TreeNodeDto>>.Success(children);
        }
    }
}
