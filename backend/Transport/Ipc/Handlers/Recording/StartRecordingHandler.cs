using Business.Recording.Session;
using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>Starts recording, unless StepinFlow cannot see the screen or hear the keyboard and mouse.</summary>
    public class StartRecordingHandler
    {
        private readonly IRecordingSessionService _recordingSessionService;
        private readonly ISystemPermissionService _systemPermissionService;

        public StartRecordingHandler(IRecordingSessionService recordingSessionService, ISystemPermissionService systemPermissionService)
        {
            _recordingSessionService = recordingSessionService;
            _systemPermissionService = systemPermissionService;
        }

        public async Task<ResultDto<bool>> HandleAsync(RecordingStartDto dto, CancellationToken ct)
        {
            SystemPermissionStatusDto permissions = _systemPermissionService.GetStatus();
            if (permissions.Desktop.State != PermissionStateEnum.GRANTED)
                return ResultDto<bool>.Failure("Desktop control is off, so StepinFlow cannot see the screen. Allow it from Home.");

            if (permissions.Input.State != PermissionStateEnum.GRANTED)
                return ResultDto<bool>.Failure("Input monitoring is off, so StepinFlow cannot hear the keyboard and mouse. Allow it from Home.");

            return await _recordingSessionService.StartAsync(dto.FlowId, dto.ElectronProcessId, ct);
        }
    }
}
