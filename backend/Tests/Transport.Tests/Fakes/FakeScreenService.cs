using System.Drawing;

using Core.Models.Business;
using Core.Ports;

namespace Transport.Tests.Fakes
{
    /// <summary>No monitors unless a test adds them, so validation finds none missing.</summary>
    public sealed class FakeScreenService : IScreenService
    {
        public List<MonitorInfo> Monitors { get; } = new List<MonitorInfo>();

        public IReadOnlyList<MonitorInfo> GetAllMonitors()
        {
            return Monitors;
        }

        public Rectangle GetVirtualScreenBounds()
        {
            throw new NotImplementedException();
        }
    }
}
