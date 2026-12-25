using System.Drawing;
using Core.Models.Business;
using Core.Models.Dtos;
using Core.Ports;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What was selected on the overlay, cut from the screenshots it showed.</summary>
    public sealed class SystemCropScreenshotsHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private List<ScreenshotMonitorResponseDto> _shown = [];

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task ShowAsync()
        {
            _app.Screenshots.Screen = TestPicture.Noise(60, 30);
            _app.Screens
                .WithMonitor("left", new Rectangle(0, 0, 40, 30), 96)
                .WithMonitor("right", new Rectangle(40, 0, 20, 30), 96, isPrimary: true);

            _shown = await _app.CallAsync<List<ScreenshotMonitorResponseDto>>("System.captureForOverlay");
        }

        private ScreenshotCropRequestDto Selection(int x, int y, int width, int height)
        {
            return new ScreenshotCropRequestDto { Region = new ScreenRectangleDto { X = x, Y = y, Width = width, Height = height }, Screenshots = _shown };
        }

        [Fact]
        public async Task A_selection_across_two_monitors_takes_each_part_from_its_own_screenshot()
        {
            await ShowAsync();

            byte[] png = await _app.CallAsync<byte[]>("System.cropScreenshots", Selection(35, 4, 12, 8));

            RawImage cut = _app.Service<IImageCodecService>().Decode(png);
            (cut.Width, cut.Height).ShouldBe((12, 8));
            cut.Pixels.ShouldBe(_app.Screenshots.Capture(new Rectangle(35, 4, 12, 8)).Pixels);
        }

        [Fact]
        public async Task A_selection_with_nothing_in_it_is_refused()
        {
            await ShowAsync();

            (await _app.RefusedAsync("System.cropScreenshots", Selection(5, 5, 0, 8))).ShouldBe("Nothing was selected to cut.");
            (await _app.RefusedAsync("System.cropScreenshots", Selection(5, 5, 8, 0))).ShouldBe("Nothing was selected to cut.");
            (await _app.RefusedAsync("System.cropScreenshots", Selection(500, 5, 8, 8))).ShouldBe("The selection is not on any of the screenshots it was cut from.");
        }
    }
}
