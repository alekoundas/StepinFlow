using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Platform.Windows.DesktopAccess
{
    /// <summary>
    /// Windows lets every program see the screen and press keys, so there is nothing to ask for.
    /// </summary>
    public sealed class DesktopAccessService : IDesktopAccessService
    {
        public DesktopAccessStatusDto GetStatus()
        {
            return new DesktopAccessStatusDto { State = DesktopAccessStateEnum.GRANTED };
        }

        public bool Request()
        {
            return false;
        }

        public Task RestoreAsync(CancellationToken ct)
        {
            return Task.CompletedTask;
        }
    }
}
