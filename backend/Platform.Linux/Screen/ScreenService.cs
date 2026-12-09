using Core.Models.Business;
using Core.Ports;
using System.Drawing;

namespace Platform.Linux.Screen
{
    /// <summary>
    /// Stands in until phase 16.1 lists the monitors the portal shares: knows none.
    /// </summary>
    public sealed class ScreenService : IScreenService
    {
        public IReadOnlyList<MonitorInfo> GetAllMonitors()
        {
            return [];
        }

        public Rectangle GetVirtualScreenBounds()
        {
            return Rectangle.Empty;
        }
    }
}
