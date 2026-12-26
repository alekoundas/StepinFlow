using Business.AreaPoint;
using Core.Ports;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Core.Models.Business.AreaPointResolution;

namespace Transport.Ipc.Handlers
{
    internal class GetFlowAreaPreviewHandler
    {
        private readonly IAreaPointResolver _areaPointResolver;
        private readonly IScreenshotService _screenshotService;
        private readonly IImageCodecService _imageCodecService;
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

        public GetFlowAreaPreviewHandler(
            IAreaPointResolver areaPointResolver,
            IScreenshotService screenshotService,
            IImageCodecService imageCodecService,
            IDbContextFactory<AppDbContext> dbContextFactory)
        {
            _areaPointResolver = areaPointResolver;
            _screenshotService = screenshotService;
            _imageCodecService = imageCodecService;
            _dbContextFactory = dbContextFactory;
        }

        public async Task<ResultDto<FlowAreaPreviewDto>> HandleAsync(int id, CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            FlowArea? area = await dbContext.FlowAreas
                .AsNoTracking()
                .Include(x => x.ParentFlowArea)
                .FirstOrDefaultAsync(x => x.Id == id, ct);

            if (area == null)
                return ResultDto<FlowAreaPreviewDto>.Failure("Entity doesnt exist in the Database!");

            AreaResolution resolution = _areaPointResolver.ResolveArea(area);

            if (!resolution.IsResolved)
            {
                return ResultDto<FlowAreaPreviewDto>.Success(new FlowAreaPreviewDto
                {
                    IsResolved = false,
                    ErrorMessage = resolution.Error,
                });
            }

            RawImage screenshot = _screenshotService.Capture(resolution.Bounds);

            return ResultDto<FlowAreaPreviewDto>.Success(new FlowAreaPreviewDto
            {
                IsResolved = true,
                LocationX = resolution.Bounds.X,
                LocationY = resolution.Bounds.Y,
                Width = resolution.Bounds.Width,
                Height = resolution.Bounds.Height,
                Dpi = resolution.Dpi,
                ScalingAreaWidth = resolution.ScalingAreaSize.Width,
                ScalingAreaHeight = resolution.ScalingAreaSize.Height,
                Screenshot = _imageCodecService.Encode(screenshot, ScreenshotFormatEnum.JPEG, 85),
            });
        }
    }
}
