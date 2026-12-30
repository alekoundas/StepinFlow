using Core.Models.Business;
using Platform.Windows.Screen;
using Platform.Windows.Tests.Desktops;
using System.Windows.Forms;
using WindowsScreen = System.Windows.Forms.Screen;

namespace Platform.Windows.Tests.Screen
{
    /// <summary>The monitors of the PC the tests execute on, beside what Windows Forms says of them.</summary>
    public sealed class ScreenServiceTests : IDisposable
    {
        // For the pixels it counts in, and to ask a window of its monitor's scale.
        private readonly HiddenDesktop _desktop = new HiddenDesktop();
        private readonly IReadOnlyList<MonitorInfo> _monitors = new ScreenService().GetAllMonitors();

        public void Dispose()
        {
            _desktop.Dispose();
        }

        [Fact]
        public void Every_monitor_is_where_Windows_has_it()
        {
            List<(string, System.Drawing.Rectangle, bool)> expected = WindowsScreen.AllScreens.Select(x => (x.DeviceName, x.Bounds, x.Primary)).ToList();

            _monitors.Select(x => (x.DeviceId, x.Bounds, x.IsPrimary)).Distinct().ShouldBe(expected, ignoreOrder: true);
        }

        // Otherwise Windows says of a monitor at 200% that it has half its pixels.
        [Fact]
        public void They_are_counted_in_their_own_pixels()
        {
            Application.HighDpiMode.ShouldBe(HighDpiMode.PerMonitorV2);
        }

        [Fact]
        public void Every_monitor_has_the_scale_its_windows_are_drawn_with()
        {
            foreach (MonitorInfo monitor in _monitors)
            {
                using HiddenWindow window = _desktop.Open(() => new HiddenForm { StartPosition = FormStartPosition.Manual, Location = monitor.Bounds.Location });

                window.Ask(() => Control.FromHandle(window.Handle.Value)!.DeviceDpi).ShouldBe(monitor.Dpi);
            }
        }

        [Fact]
        public void A_monitors_name_ends_with_its_size_and_tells_the_primary_one()
        {
            foreach (MonitorInfo monitor in _monitors)
            {
                string ending = $" ({monitor.Bounds.Width}×{monitor.Bounds.Height})";
                if (monitor.IsPrimary)
                    ending += " [Primary]";

                monitor.FriendlyName.ShouldEndWith(ending);
                monitor.FriendlyName.Length.ShouldBeGreaterThan(ending.Length);
            }
        }

        // Windows calls most monitors "Generic PnP Monitor".
        [Fact]
        public void One_that_Windows_has_no_name_for_has_its_number()
        {
            for (int i = 0; i < _monitors.Count; i++)
            {
                _monitors[i].FriendlyName.ShouldNotContain("Generic");
                _monitors[i].FriendlyName.ShouldNotContain("PnP");
                if (_monitors[i].FriendlyName.StartsWith("Monitor", StringComparison.Ordinal))
                    _monitors[i].FriendlyName.ShouldStartWith($"Monitor {i + 1} (");
                if (!_monitors[i].IsVirtual)
                    _monitors[i].FriendlyName.ShouldNotStartWith("Virtual Monitor");
            }
        }
    }
}
