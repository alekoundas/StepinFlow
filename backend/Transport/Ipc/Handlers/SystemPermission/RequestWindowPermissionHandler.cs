using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>Requests window control and returns: StepinFlow's extension is put in GNOME. SYSTEM_PERMISSION_CHANGED says how it went.</summary>
    internal class RequestWindowPermissionHandler
    {
        private readonly ISystemPermissionService _systemPermissionService;

        public RequestWindowPermissionHandler(ISystemPermissionService systemPermissionService)
        {
            _systemPermissionService = systemPermissionService;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (!_systemPermissionService.RequestWindow())
                return Task.FromResult(ResultDto<bool>.Failure("Window control is on, being requested, or not asked for on this desktop."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
