using Core.Enums;
using Core.Ports;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    public class SystemInputRecordHotkeyStartHandler
    {
        private readonly IInputRecordService _inputRecordService;
        private readonly ISystemPermissionService _systemPermissionService;

        public SystemInputRecordHotkeyStartHandler(IInputRecordService inputRecordService, ISystemPermissionService systemPermissionService)
        {
            _inputRecordService = inputRecordService;
            _systemPermissionService = systemPermissionService;
        }

        public async Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (_systemPermissionService.GetStatus().Input.State != PermissionStateEnum.GRANTED)
                return ResultDto<bool>.Failure("Input monitoring is off, so StepinFlow cannot hear the keyboard and mouse. Allow it from Home.");

            return ResultDto<bool>.Success(await _inputRecordService.StartRecordingHotkeyAsync());
        }
    }
}
