using Core.Enums;
using Core.Ports;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    public class SystemInputRecordPointCaptureStartHandler
    {
        private readonly IInputRecordService _inputRecordService;
        private readonly ISystemPermissionService _systemPermissionService;

        public SystemInputRecordPointCaptureStartHandler(IInputRecordService inputRecordService, ISystemPermissionService systemPermissionService)
        {
            _inputRecordService = inputRecordService;
            _systemPermissionService = systemPermissionService;
        }

        public async Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (_systemPermissionService.GetStatus().Input.State != PermissionStateEnum.GRANTED)
                return ResultDto<bool>.Failure("Input monitoring is off, so StepinFlow cannot hear the keyboard and mouse. Allow it from Home.");

            bool result = await _inputRecordService.StartRecordingPointCaptureAsync();

            if (result)
            {
                return ResultDto<bool>.Success(true);
            }

            return ResultDto<bool>.Failure("A recording is already running.");
        }
    }
}
