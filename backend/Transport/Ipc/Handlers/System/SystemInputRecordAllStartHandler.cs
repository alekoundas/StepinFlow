using AutoMapper;
using Core.Enums;
using Core.Ports;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    public class SystemInputRecordAllStartHandler
    {
        private readonly IMapper _mapper;
        private readonly IInputRecordService _inputRecordService;
        private readonly ISystemPermissionService _systemPermissionService;

        public SystemInputRecordAllStartHandler(IMapper mapper, IInputRecordService inputRecordService, ISystemPermissionService systemPermissionService)
        {
            _mapper = mapper;
            _inputRecordService= inputRecordService;
            _systemPermissionService = systemPermissionService;
        }

        public async Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (_systemPermissionService.GetStatus().Input.State != PermissionStateEnum.GRANTED)
                return ResultDto<bool>.Failure("Input monitoring is off, so StepinFlow cannot hear the keyboard and mouse. Allow it from Home.");

            string? whyNot = await _inputRecordService.StartRecordingAllAsync();
            if (whyNot != null)
                return ResultDto<bool>.Failure(whyNot);

            return ResultDto<bool>.Success(true);
        }
    }
}
