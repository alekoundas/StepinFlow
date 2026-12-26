using Core.Models.Business;
using Core.Ports;
using Platform.Linux.RemoteDesktop;
using System.Drawing;

namespace Platform.Linux.Screen
{
    /// <summary>
    /// Screenshots from the shared monitors' streams, the newest image of each.
    /// </summary>
    internal sealed class ScreenshotService : IScreenshotService
    {
        private readonly RemoteDesktopSession _session;

        public ScreenshotService(RemoteDesktopSession session)
        {
            _session = session;
        }

        public RawImage Capture(Rectangle bounds)
        {
            return _session.Streams().Capture(bounds);
        }
    }
}
