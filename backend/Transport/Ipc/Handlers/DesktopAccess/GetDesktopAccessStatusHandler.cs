using Core.Models.Dtos;
using Core.Ports;

namespace Transport.Ipc.Handlers
{
    /// <summary>Whether StepinFlow may see the screen and press keys, for the card on Home.</summary>
    public class GetDesktopAccessStatusHandler
    {
        private readonly IDesktopAccessService _desktopAccessService;

        public GetDesktopAccessStatusHandler(IDesktopAccessService desktopAccessService)
        {
            _desktopAccessService = desktopAccessService;
        }

        public Task<ResultDto<DesktopAccessStatusDto>> HandleAsync(CancellationToken ct)
        {
            DesktopAccessStatusDto status = _desktopAccessService.GetStatus();
            return Task.FromResult(ResultDto<DesktopAccessStatusDto>.Success(status));
        }
    }
}
