using System.ComponentModel;
using System.Drawing;
using Core.Models.Business;
using Core.Ports;
using Platform.Windows.Native;
using Platform.Windows.Screen;
using Platform.Windows.Tests.Desktops;
using Platform.Windows.Tests.Native;
using Tests.Shared.Ports;

namespace Platform.Windows.Tests.Screen
{
    /// <summary>The screen the tests execute on, looked at and not changed.</summary>
    public sealed class ScreenshotServiceTests : BaseScreenshotServiceTests
    {
        private readonly ScreenshotService _screenshots = new ScreenshotService();

        public ScreenshotServiceTests()
        {
            NativeScreenMetrics.EnablePerMonitorDpiAwareness();
        }

        protected override IScreenshotService Screenshots
        {
            get { return _screenshots; }
        }

        protected override bool IsShown
        {
            get { return NativeDesktop.IsShown(); }
        }

        // As when the PC is locked.
        [Fact]
        public void There_is_no_picture_of_a_desktop_that_is_not_shown()
        {
            using HiddenDesktop desktop = new HiddenDesktop();
            IScreenshotService screenshots = desktop.Reach<IScreenshotService>(_screenshots);

            Should.Throw<Win32Exception>(() => screenshots.Capture(new Rectangle(0, 0, 10, 10)));
        }

        // A screen that shows something.
        [Fact]
        [Trait("Category", "Desktop")]
        public void Every_monitor_is_captured_whole_with_its_picture()
        {
            foreach (MonitorInfo monitor in NativeScreenMetrics.GetAllMonitors())
            {
                RawImage screenshot = _screenshots.Capture(monitor.Bounds);

                (screenshot.Width, screenshot.Height).ShouldBe((monitor.Bounds.Width, monitor.Bounds.Height));
                screenshot.Pixels.Distinct().Count().ShouldBeGreaterThan(2);
            }
        }
    }
}
