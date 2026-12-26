using Core.Enums;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace Transport.Ipc.Handlers
{
    internal class GetLookupFlowAreaHandler
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

        public GetLookupFlowAreaHandler(IDbContextFactory<AppDbContext> dbContextFactory)
        {
            _dbContextFactory = dbContextFactory;
        }

        public async Task<ResultDto<LookupResponseDto>> HandleAsync(LookupRequestDto dto, CancellationToken ct)
        {
            if (dto.FlowId == null)
                return ResultDto<LookupResponseDto>.Success(new LookupResponseDto());

            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            List<LookupItemDto> items = await dbContext.FlowAreas
                .AsNoTracking()
                .Where(x => x.FlowId == dto.FlowId)
                .Where(x => dto.FlowAreaType == null || x.Type == dto.FlowAreaType)
                .Where(x => !dto.OnlyRoots || x.ParentFlowAreaId == null)
                .Where(x => !dto.ExcludedIds.Contains(x.Id))
                .OrderBy(x => x.Name)
                .Select(x => new LookupItemDto
                {
                    Value = x.Id.ToString(CultureInfo.InvariantCulture),
                    Label = x.Name,
                    Description = x.Type.ToString(),
                    // What a location in it is measured in follows from this. Unset inherits the
                    // parent's, and an area with neither scales with DPI.
                    ExtraData = new
                    {
                        ScalesWith = x.ScalesWith ?? (x.ParentFlowArea != null ? x.ParentFlowArea.ScalesWith : null) ?? ScalesWithEnum.DPI,
                    },
                })
                .ToListAsync(ct);

            // In memory: SQLite ignores the case of A to Z alone.
            if (!string.IsNullOrWhiteSpace(dto.SearchText))
                items = items.Where(x => x.Label.Contains(dto.SearchText, StringComparison.OrdinalIgnoreCase)).ToList();

            return ResultDto<LookupResponseDto>.Success(new LookupResponseDto { Data = items, TotalRecords = items.Count });
        }
    }
}
