using Business.AppSettings;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    internal class GetAppSettingsHandler
    {
        private readonly IAppSettingService _appSettingService;

        public GetAppSettingsHandler(IAppSettingService appSettingService)
        {
            _appSettingService = appSettingService;
        }

        public async Task<ResultDto<IReadOnlyList<AppSettingDto>>> HandleAsync(CancellationToken ct)
        {
            return ResultDto<IReadOnlyList<AppSettingDto>>.Success(await _appSettingService.GetAllAsync(ct));
        }
    }
}
