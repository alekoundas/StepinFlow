using Business.Input;
using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    internal class SystemStopInputCaptureHandler
    {
        private readonly IInputListenerService _inputListenerService;

        public SystemStopInputCaptureHandler(IInputListenerService inputListenerService)
        {
            _inputListenerService = inputListenerService;
        }

        // A capture that is off already is no failure: the settings page stops it twice.
        public async Task<ResultDto<bool>> HandleAsync(InputCaptureEnum capture, CancellationToken ct)
        {
            _inputListenerService.StopCapture(capture);
            return ResultDto<bool>.Success(true);
        }
    }
}
