using Core.Models.Business;
using Core.Ports;
using Platform.Windows.Native;

namespace Platform.Windows.Screen
{
    /// <summary>
    /// Thin over <see cref="NativeScreenMetrics"/>, which stays static because enabling DPI awareness
    /// runs once at startup, before a container exists.
    /// </summary>
    internal sealed class ScreenService : IScreenService
    {
        public IReadOnlyList<MonitorInfo> GetAllMonitors()
        {
            return NativeScreenMetrics.GetAllMonitors();
        }
    }
}
