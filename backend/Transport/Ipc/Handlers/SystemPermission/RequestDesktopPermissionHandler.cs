using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>Requests desktop control and returns. SYSTEM_PERMISSION_CHANGED says how it went.</summary>
    internal class RequestDesktopPermissionHandler
    {
        private readonly ISystemPermissionService _systemPermissionService;

        public RequestDesktopPermissionHandler(ISystemPermissionService systemPermissionService)
        {
            _systemPermissionService = systemPermissionService;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (!_systemPermissionService.RequestDesktop())
                return Task.FromResult(ResultDto<bool>.Failure("Desktop control is on, being requested, or not available on this desktop."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
