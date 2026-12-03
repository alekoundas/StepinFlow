using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Transport.Ipc.Handlers
{
    public class GetLazyFlowAreaHandler
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

        public GetLazyFlowAreaHandler(IDbContextFactory<AppDbContext> dbContextFactory)
        {
            _dbContextFactory = dbContextFactory;
        }

        public async Task<ResultDto<LazyResponseDto<FlowAreaDto>>> HandleAsync(LazyRequestDto dto, CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            List<FlowAreaDto> flowAreaDtos = await dbContext.FlowAreas
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new FlowAreaDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Type = x.Type,
                    IsMain = x.IsMain,

                    ParentFlowAreaId = x.ParentFlowAreaId,
                    SizingMode = x.SizingMode,
                    LocationX = x.LocationX,
                    LocationY = x.LocationY,
                    Width = x.Width,
                    Height = x.Height,
                    RatioX = x.RatioX,
                    RatioY = x.RatioY,
                    RatioWidth = x.RatioWidth,
                    RatioHeight = x.RatioHeight,

                    ProcessName = x.ProcessName,
                    TitlePattern = x.TitlePattern,
                    TitleMatchMode = x.TitleMatchMode,
                    IgnoreWindowBorders = x.IgnoreWindowBorders,
                    LaunchCommand = x.LaunchCommand,

                    TabAddress = x.TabAddress,

                    MonitorDeviceName = x.MonitorDeviceName,

                    ScalesWith = x.ScalesWith,
                    AspectRatioWidth = x.AspectRatioWidth,
                    AspectRatioHeight = x.AspectRatioHeight,
                    AuthoredDpi = x.AuthoredDpi,

                    FlowId = x.FlowId,
                    FlowStepsCount = x.FlowSteps.Count(),
                    ParentName = x.ParentFlowArea != null ? x.ParentFlowArea.Name : string.Empty,
                })
                .ToListAsync(ct);

            LazyResponseDto<FlowAreaDto> dataTableResponseDto = new LazyResponseDto<FlowAreaDto>();
            dataTableResponseDto.Data = flowAreaDtos;
            dataTableResponseDto.TotalRecords = flowAreaDtos.Count;

            return ResultDto<LazyResponseDto<FlowAreaDto>>.Success(dataTableResponseDto);
        }
    }
}
