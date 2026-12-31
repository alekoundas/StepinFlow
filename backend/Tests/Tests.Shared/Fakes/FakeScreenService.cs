using System.Drawing;

using Core.Models.Business;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>The monitors a test gives it, and none until then.</summary>
    public sealed class FakeScreenService : IScreenService
    {
        public List<MonitorInfo> Monitors { get; } = new List<MonitorInfo>();

        public int AskedCount { get; private set; }

        public FakeScreenService WithMonitor(string deviceId, Rectangle bounds, int dpi, bool isPrimary = false)
        {
            Monitors.Add(new MonitorInfo { DeviceId = deviceId, Bounds = bounds, Dpi = dpi, IsPrimary = isPrimary });
            return this;
        }

        public IReadOnlyList<MonitorInfo> GetAllMonitors()
        {
            AskedCount++;
            return Monitors;
        }
    }
}
