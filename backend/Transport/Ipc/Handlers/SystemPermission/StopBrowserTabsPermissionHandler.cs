using Business.Engine;
using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// Stops the flow executing, then ends browser tabs and returns: the desktop's accessibility is
    /// turned off, for every program. SYSTEM_PERMISSION_CHANGED says how it went.
    /// </summary>
    internal class StopBrowserTabsPermissionHandler
    {
        private readonly ISystemPermissionService _systemPermissionService;
        private readonly IExecutionEngine _executionEngine;

        public StopBrowserTabsPermissionHandler(ISystemPermissionService systemPermissionService, IExecutionEngine executionEngine)
        {
            _systemPermissionService = systemPermissionService;
            _executionEngine = executionEngine;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            // First, so the flow ends as stopped rather than failing at its next tab.
            _executionEngine.Stop();

            if (!_systemPermissionService.StopBrowserTabs())
                return Task.FromResult(ResultDto<bool>.Failure("Browser tabs are not on, or not available on this desktop."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
