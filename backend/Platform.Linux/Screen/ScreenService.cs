using Core.Models.Business;
using Core.Ports;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.Screen
{
    /// <summary>
    /// The monitors the person shared, in physical pixels, named by their Wayland connectors.
    /// </summary>
    internal sealed class ScreenService : IScreenService
    {
        private readonly RemoteDesktopSession _session;

        public ScreenService(RemoteDesktopSession session)
        {
            _session = session;
        }

        public IReadOnlyList<MonitorInfo> GetAllMonitors()
        {
            return _session.Streams().Monitors().Select(ToMonitorInfo).ToList();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The DPI Windows would give it: 96 at 100%, from how many pixels each logical unit holds.
        private static MonitorInfo ToMonitorInfo(SharedMonitor monitor)
        {
            int dpi = 96;
            if (monitor.LogicalBounds.Width > 0)
                dpi = (int)Math.Round(96.0 * monitor.Bounds.Width / monitor.LogicalBounds.Width);

            return new MonitorInfo
            {
                DeviceId = monitor.DeviceId,
                FriendlyName = monitor.FriendlyName,
                IsPrimary = monitor.IsPrimary,
                Bounds = monitor.Bounds,
                Dpi = dpi,
            };
        }
    }
}
