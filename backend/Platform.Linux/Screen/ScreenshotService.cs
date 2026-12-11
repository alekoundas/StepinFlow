using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using Core.Ports;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;
using System.Drawing;

namespace Platform.Linux.Screen
{
    /// <summary>
    /// Screenshots from the shared monitors' streams, the newest image of each.
    /// </summary>
    public sealed class ScreenshotService : IScreenshotService
    {
        private const string NO_WINDOWS_YET = "Capturing a window is not available on Linux yet: it comes with the window adapters.";

        private readonly RemoteDesktopSession _session;
        private readonly IImageCodecService _imageCodecService;

        public ScreenshotService(RemoteDesktopSession session, IImageCodecService imageCodecService)
        {
            _session = session;
            _imageCodecService = imageCodecService;
        }

        public byte[] Capture(Rectangle rect, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            return _imageCodecService.Encode(_session.Streams().Capture(rect), screenshotFormat, jpegQuality);
        }

        public RawImage CaptureRaw(Rectangle rect)
        {
            return _session.Streams().Capture(rect);
        }

        public byte[] CaptureVirtualScreen(ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            ScreenCastStreams streams = _session.Streams();
            Rectangle bounds = MonitorLayout.VirtualBounds(streams.Monitors());

            return _imageCodecService.Encode(streams.Capture(bounds), screenshotFormat, jpegQuality);
        }

        // A monitor area's bounds are that monitor's already, and every image is the monitor's own.
        public byte[] CaptureResolvedArea(FlowArea area, Rectangle bounds, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            return _imageCodecService.Encode(_session.Streams().Capture(bounds), screenshotFormat, jpegQuality);
        }

        public byte[] CaptureAppWindow(string appWindowName, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            throw new PlatformNotSupportedException(NO_WINDOWS_YET);
        }

        // Empty when no shared monitor has the name, as on Windows.
        public byte[] CaptureMonitor(string deviceName, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            ScreenCastStreams streams = _session.Streams();

            SharedMonitor? monitor = streams.Monitors().FirstOrDefault(x => string.Equals(x.DeviceId, deviceName, StringComparison.OrdinalIgnoreCase));
            if (monitor == null)
                return [];

            return _imageCodecService.Encode(streams.Capture(monitor.Bounds), screenshotFormat, jpegQuality);
        }
    }
}
