using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using Core.Ports;
using System.Drawing;

namespace Platform.Linux.Screen
{
    /// <summary>
    /// Stands in until phase 16.1 takes screenshots through the ScreenCast portal, and encodes
    /// with OpenCV in Platform.Shared: refuses all of it.
    /// </summary>
    public sealed class ScreenshotService : IScreenshotService
    {
        private const string NOT_ON_LINUX_YET = "Screenshots are not available on Linux yet.";

        public byte[] Capture(Rectangle rect, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public RawImage CaptureRaw(Rectangle rect)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public byte[] Encode(RawImage image, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public RawImage Decode(byte[] encoded)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public byte[] CaptureVirtualScreen(ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public byte[] CaptureResolvedArea(FlowArea area, Rectangle bounds, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public byte[] CaptureAppWindow(string appWindowName, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public byte[] CaptureMonitor(string deviceName, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }
    }
}
