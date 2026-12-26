using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>Requests browser tabs and returns: the desktop's accessibility is turned on. SYSTEM_PERMISSION_CHANGED says how it went.</summary>
    internal class RequestBrowserTabsPermissionHandler
    {
        private readonly ISystemPermissionService _systemPermissionService;

        public RequestBrowserTabsPermissionHandler(ISystemPermissionService systemPermissionService)
        {
            _systemPermissionService = systemPermissionService;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (!_systemPermissionService.RequestBrowserTabs())
                return Task.FromResult(ResultDto<bool>.Failure("Browser tabs are on, being turned, or not available on this desktop."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
