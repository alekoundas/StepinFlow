using System.Drawing;

using Core.Models.Business;
using Platform.Windows.Native;
using Platform.Windows.Screen;

namespace Platform.Windows.Tests.Screen
{
    public sealed class ScreenshotServiceTests
    {
        private readonly ScreenshotService _screenshots = new ScreenshotService();

        [Theory]
        [InlineData(0, 10)]
        [InlineData(10, 0)]
        public void An_empty_rectangle_gives_an_empty_screenshot(int width, int height)
        {
            _screenshots.Capture(new Rectangle(0, 0, width, height)).IsEmpty.ShouldBeTrue();
        }

        // A live desktop only.
        [Fact]
        [Trait("Category", "Desktop")]
        public void Every_monitor_is_captured_whole_with_its_picture()
        {
            NativeScreenMetrics.EnablePerMonitorDpiAwareness();

            foreach (MonitorInfo monitor in NativeScreenMetrics.GetAllMonitors())
            {
                RawImage screenshot = _screenshots.Capture(monitor.Bounds);

                (screenshot.Width, screenshot.Height).ShouldBe((monitor.Bounds.Width, monitor.Bounds.Height));
                screenshot.Pixels.Length.ShouldBe(screenshot.Stride * screenshot.Height);
                screenshot.Pixels.Distinct().Count().ShouldBeGreaterThan(2);
            }
        }
    }
}
