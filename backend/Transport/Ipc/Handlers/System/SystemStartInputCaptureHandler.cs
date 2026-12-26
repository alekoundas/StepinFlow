using Business.Input;
using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    internal class SystemStartInputCaptureHandler
    {
        private readonly IInputListenerService _inputListenerService;
        private readonly ISystemPermissionService _systemPermissionService;

        public SystemStartInputCaptureHandler(IInputListenerService inputListenerService, ISystemPermissionService systemPermissionService)
        {
            _inputListenerService = inputListenerService;
            _systemPermissionService = systemPermissionService;
        }

        public async Task<ResultDto<bool>> HandleAsync(InputCaptureEnum capture, CancellationToken ct)
        {
            SystemPermissionStatusDto permissions = _systemPermissionService.GetStatus();

            // On Linux a press's place comes from the screen's stream. A key has no place.
            if (capture != InputCaptureEnum.HOTKEY && permissions.Desktop.State != PermissionStateEnum.GRANTED)
                return ResultDto<bool>.Failure("Desktop control is off, so StepinFlow cannot see the screen. Allow it from Home.");

            if (permissions.Input.State != PermissionStateEnum.GRANTED)
                return ResultDto<bool>.Failure("Input monitoring is off, so StepinFlow cannot hear the keyboard and mouse. Allow it from Home.");

            string? whyNot = _inputListenerService.StartCapture(capture);
            if (whyNot != null)
                return ResultDto<bool>.Failure(whyNot);

            return ResultDto<bool>.Success(true);
        }
    }
}
