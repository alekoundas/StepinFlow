using System.Drawing;
using Core.Models.Business;
using Core.Models.Dtos;
using Core.Ports;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What the overlay shows while something is picked on the screen.</summary>
    public sealed class SystemCaptureForOverlayHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // A template is cut from it, so it has to be what is on the screen to the pixel.
        [Fact]
        public async Task Every_monitor_comes_with_what_is_on_it()
        {
            _app.Screenshots.Screen = TestPicture.Noise(60, 30);
            _app.Screens
                .WithMonitor("primary", new Rectangle(0, 0, 40, 30), 144, isPrimary: true)
                .WithMonitor("right", new Rectangle(40, 5, 20, 10), 96);

            IReadOnlyList<ScreenshotMonitorResponseDto> monitors = await _app.CallAsync<IReadOnlyList<ScreenshotMonitorResponseDto>>("System.captureForOverlay");

            monitors.Select(x => (x.DeviceId, x.X, x.Y, x.Width, x.Height, x.Dpi)).ShouldBe([("primary", 0, 0, 40, 30, 144), ("right", 40, 5, 20, 10, 96)]);
            RawImage right = _app.Service<IImageCodecService>().Decode(monitors[1].Screenshot);
            right.Pixels.ShouldBe(_app.Screenshots.Capture(new Rectangle(40, 5, 20, 10)).Pixels);
        }
    }
}
