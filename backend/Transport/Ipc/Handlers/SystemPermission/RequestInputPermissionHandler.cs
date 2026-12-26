using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>Requests input monitoring and returns: the desktop asks for an admin password. SYSTEM_PERMISSION_CHANGED says how it went.</summary>
    internal class RequestInputPermissionHandler
    {
        private readonly ISystemPermissionService _systemPermissionService;

        public RequestInputPermissionHandler(ISystemPermissionService systemPermissionService)
        {
            _systemPermissionService = systemPermissionService;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (!_systemPermissionService.RequestInput())
                return Task.FromResult(ResultDto<bool>.Failure("Input monitoring is on, being requested, or not available on this desktop."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
