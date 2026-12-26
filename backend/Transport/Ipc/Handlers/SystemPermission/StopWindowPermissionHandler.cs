using Business.Engine;
using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// Stops the flow executing, then ends window control and returns: StepinFlow's extension is
    /// removed from GNOME. SYSTEM_PERMISSION_CHANGED says how it went.
    /// </summary>
    internal class StopWindowPermissionHandler
    {
        private readonly ISystemPermissionService _systemPermissionService;
        private readonly IExecutionEngine _executionEngine;

        public StopWindowPermissionHandler(ISystemPermissionService systemPermissionService, IExecutionEngine executionEngine)
        {
            _systemPermissionService = systemPermissionService;
            _executionEngine = executionEngine;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            // First, so the flow ends as stopped rather than failing at its next window.
            _executionEngine.Stop();

            if (!_systemPermissionService.StopWindow())
                return Task.FromResult(ResultDto<bool>.Failure("Window control is not on, or not asked for on this desktop."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
