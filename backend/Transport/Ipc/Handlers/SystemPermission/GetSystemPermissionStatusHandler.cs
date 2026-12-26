using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>The permissions, for Home's card and the banner.</summary>
    internal class GetSystemPermissionStatusHandler
    {
        private readonly ISystemPermissionService _systemPermissionService;

        public GetSystemPermissionStatusHandler(ISystemPermissionService systemPermissionService)
        {
            _systemPermissionService = systemPermissionService;
        }

        public Task<ResultDto<SystemPermissionStatusDto>> HandleAsync(CancellationToken ct)
        {
            SystemPermissionStatusDto status = _systemPermissionService.GetStatus();
            return Task.FromResult(ResultDto<SystemPermissionStatusDto>.Success(status));
        }
    }
}
