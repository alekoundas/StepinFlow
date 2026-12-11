using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>Requests desktop access and returns. DESKTOP_ACCESS_STATUS_CHANGE says how it went.</summary>
    public class RequestDesktopAccessHandler
    {
        private readonly IDesktopAccessService _desktopAccessService;

        public RequestDesktopAccessHandler(IDesktopAccessService desktopAccessService)
        {
            _desktopAccessService = desktopAccessService;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (!_desktopAccessService.Request())
                return Task.FromResult(ResultDto<bool>.Failure("Desktop access is granted, being requested, or not available on this desktop."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
