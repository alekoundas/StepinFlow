using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;

namespace Platform.Windows.Screen
{
    /// <summary>
    /// Windows lets every program see the screen and press keys, so there is nothing to ask for.
    /// </summary>
    public sealed class ScreenSharingService : IScreenSharingService
    {
        public ScreenSharingStatusDto GetStatus()
        {
            return new ScreenSharingStatusDto { State = ScreenSharingStateEnum.SHARING };
        }

        public bool Start()
        {
            return false;
        }

        public Task ResumeAsync(CancellationToken ct)
        {
            return Task.CompletedTask;
        }
    }
}
