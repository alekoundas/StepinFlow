using Business.Engine;
using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// Stops the flow executing, then ends desktop control and forgets the desktop's answer.
    /// SYSTEM_PERMISSION_CHANGED says so.
    /// </summary>
    internal class StopDesktopPermissionHandler
    {
        private readonly ISystemPermissionService _systemPermissionService;
        private readonly IExecutionEngine _executionEngine;

        public StopDesktopPermissionHandler(ISystemPermissionService systemPermissionService, IExecutionEngine executionEngine)
        {
            _systemPermissionService = systemPermissionService;
            _executionEngine = executionEngine;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            // First, so the flow ends as stopped rather than failing at its next screenshot.
            _executionEngine.Stop();

            if (!_systemPermissionService.StopDesktop())
                return Task.FromResult(ResultDto<bool>.Failure("Desktop control is not on, or cannot be stopped on this desktop."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
