using System.Drawing;

using Core.Models.Business;
using Core.Models.Dtos;
using Transport.Ipc.Handlers;
using Transport.Tests.Fakes;

namespace Transport.Tests.Overlay
{
    /// <summary>The overlay draws each monitor's screenshot where that monitor is, at its own scale.</summary>
    public sealed class SystemCaptureForOverlayHandlerTests
    {
        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        [Fact]
        public async Task Every_monitor_comes_with_a_screenshot_of_its_own()
        {
            FakeScreenService screens = new FakeScreenService();
            screens.Monitors.Add(new MonitorInfo { DeviceId = "primary", Bounds = new Rectangle(0, 0, 40, 30), Dpi = 144 });
            screens.Monitors.Add(new MonitorInfo { DeviceId = "right", Bounds = new Rectangle(40, 5, 20, 10), Dpi = 96 });

            SystemCaptureForOverlayHandler handler = new SystemCaptureForOverlayHandler(new FakeScreenshotService(), screens, new FakeImageCodecService());
            ResultDto<IReadOnlyList<ScreenshotMonitorResponseDto>> result = await handler.HandleAsync(Ct);

            result.Data!.Select(x => (x.DeviceId, x.X, x.Y, x.Width, x.Height, x.Dpi)).ShouldBe([("primary", 0, 0, 40, 30, 144), ("right", 40, 5, 20, 10, 96)]);
            result.Data![0].Screenshot.ShouldBe(new byte[] { 0, 0, 40, 30 });
            result.Data![1].Screenshot.ShouldBe(new byte[] { 40, 5, 20, 10 });
        }
    }
}
