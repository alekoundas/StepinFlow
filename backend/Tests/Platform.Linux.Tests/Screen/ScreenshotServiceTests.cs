using System.Drawing;
using Core.Models.Business;
using Core.Ports;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Screen;
using Platform.Linux.Tests.RemoteDesktop;
using Tests.Shared;
using Tests.Shared.Ports;

namespace Platform.Linux.Tests.Screen
{
    /// <summary>Screenshots of a desktop with one monitor, which StepinFlow is allowed to see.</summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class ScreenshotServiceTests : BaseScreenshotServiceTests, IAsyncLifetime
    {
        private readonly TestEnvironment _environment = new TestEnvironment();
        private readonly RawImage _picture = TestPicture.Colours(64, 48);
        private AllowedDesktop? _desktop;
        private RemoteDesktopSession? _session;

        protected override IScreenshotService Screenshots
        {
            get { return new ScreenshotService(_session!); }
        }

        public async ValueTask InitializeAsync()
        {
            _desktop = await AllowedDesktop.StartAsync(_picture);
            _environment.SetDesktop("wayland", "KDE");
            _session = await _desktop.OpenAsync();
        }

        public async ValueTask DisposeAsync()
        {
            _session?.Dispose();
            if (_desktop != null)
                await _desktop.DisposeAsync();
            _environment.Dispose();
        }

        [Fact]
        public void It_has_what_is_on_the_screen()
        {
            Screenshots.Capture(new Rectangle(0, 0, 64, 48)).Pixels.ShouldBe(_picture.Pixels);
        }
    }
}
