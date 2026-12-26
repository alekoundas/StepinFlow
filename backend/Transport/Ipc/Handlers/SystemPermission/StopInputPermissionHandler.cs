using Business.Engine;
using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// Stops the flow executing, then ends input monitoring and returns: the desktop asks for the
    /// password again. SYSTEM_PERMISSION_CHANGED says how it went.
    /// </summary>
    internal class StopInputPermissionHandler
    {
        private readonly ISystemPermissionService _systemPermissionService;
        private readonly IExecutionEngine _executionEngine;

        public StopInputPermissionHandler(ISystemPermissionService systemPermissionService, IExecutionEngine executionEngine)
        {
            _systemPermissionService = systemPermissionService;
            _executionEngine = executionEngine;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            // Without it no hotkey could pause or stop the flow.
            _executionEngine.Stop();

            if (!_systemPermissionService.StopInput())
                return Task.FromResult(ResultDto<bool>.Failure("Input monitoring is not on, or cannot be stopped on this desktop."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
