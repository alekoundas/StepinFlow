using Core.Ports;
using Platform.Windows.Native;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Platform.Windows.Screen
{
    public sealed class ScreenshotService : IScreenshotService
    {
        private readonly IWindowsGraphicsCaptureService _windowsGraphicsCaptureService;
        private readonly IWindowService _windowService;

        public ScreenshotService(IWindowsGraphicsCaptureService windowsGraphicsCaptureService, IWindowService windowService)
        {
            _windowsGraphicsCaptureService = windowsGraphicsCaptureService;
            _windowService = windowService;
        }


        // ================================================================
        // Public methods
        // ================================================================
        public byte[] Capture(Rectangle rect, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            using Bitmap bmp = CaptureGraphics(rect, screenshotFormat, jpegQuality);

            byte[] result = Compress(bmp, screenshotFormat, jpegQuality);
            return result;
        }

        public byte[] CaptureMonitor(string deviceName, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            byte[] result = [];
            IntPtr hMon = ScreenMetrics.FindHMonitorById(deviceName);
            byte[]? monitorBytes = _windowsGraphicsCaptureService.CaptureMonitorRaw(hMon, out int monitorWidth, out int monitorHeight);

            if (monitorBytes != null)
                result = Compress(monitorBytes, monitorWidth, monitorHeight, screenshotFormat, jpegQuality);

            return result;
        }

        public byte[] CaptureAppWindow(string appWindowName, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            byte[] result = [];

            WindowHandle hwnd = _windowService.FindWindow(new WindowQuery
            {
                TitlePattern = appWindowName,
                TitleMatchMode = TitleMatchModeEnum.CONTAINS,
            });

            byte[]? monitorBytes = _windowsGraphicsCaptureService.CaptureMonitorRaw(hwnd.Value, out int width, out int height);

            if (monitorBytes != null)
                result = Compress(monitorBytes, width, height, screenshotFormat, jpegQuality);

            return result;
        }

        /// <summary>
        /// Whole desktop, every monitor, in real device pixels.
        ///
        /// A plain BitBlt of the virtual screen is not enough here: this process
        /// is DPI-unaware, so the desktop DC only covers the primary monitor's
        /// scaled coordinate space and monitors with a different scale factor
        /// come out stretched, clipped or missing entirely. Instead every monitor
        /// is captured on its own with Windows.Graphics.Capture (real pixels) and
        /// the screenshots are stitched using each monitor's DEVMODE position.
        /// </summary>
        public byte[] CaptureVirtualScreen(ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            byte[] stitched = CaptureVirtualScreenStitched(screenshotFormat, jpegQuality);
            if (stitched.Length > 0)
                return stitched;

            // Fallback for machines where per monitor capture is unavailable.
            Console.Error.WriteLine("[Screenshot] Per monitor capture failed, falling back to GDI");
            Rectangle rect = ScreenMetrics.GetVirtualScreenBounds();
            using Bitmap bmp = CaptureGraphics(rect, screenshotFormat, jpegQuality);

            return Compress(bmp, screenshotFormat, jpegQuality);
        }


        /// <summary>
        /// A MONITOR area still goes through per monitor capture, which reads the real
        /// framebuffer. Everything else is a plain rect grab of the already resolved bounds.
        /// TODO: capture APPLICATION areas through CaptureWindowRaw so an occluded window
        /// still yields its own pixels.
        /// </summary>
        public byte[] CaptureResolvedArea(FlowArea area, Rectangle bounds, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            MonitorInfo? monitor = null;
            if (area.Type == FlowAreaTypeEnum.MONITOR)
            {
                IReadOnlyList<MonitorInfo> monitors = ScreenMetrics.GetAllMonitors();

                // Empty is the primary monitor: the one choice that means the same thing on another PC.
                if (area.MonitorDeviceName.Length == 0)
                    monitor = monitors.FirstOrDefault(x => x.IsPrimary);
                else
                    monitor = monitors.FirstOrDefault(x => string.Equals(x.DeviceId, area.MonitorDeviceName, StringComparison.OrdinalIgnoreCase));
            }

            if (monitor != null)
            {
                byte[]? monitorBytes = _windowsGraphicsCaptureService.CaptureMonitorRaw(ScreenMetrics.FindHMonitorById(monitor.DeviceId), out int monitorWidth, out int monitorHeight);

                if (monitorBytes != null)
                    return Compress(monitorBytes, monitorWidth, monitorHeight, screenshotFormat, jpegQuality);
            }

            using Bitmap bmp = CaptureGraphics(bounds, screenshotFormat, jpegQuality);
            return Compress(bmp, screenshotFormat, jpegQuality);
        }



        // ================================================================
        // Private helpers
        // ================================================================

        /// <summary>
        /// Capture every monitor separately and paint the screenshots into one bitmap
        /// laid out with the monitors' real device pixel positions.
        /// Returns an empty array when no monitor could be captured.
        /// </summary>
        private byte[] CaptureVirtualScreenStitched(ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            List<MonitorInfo> monitors = ScreenMetrics.GetAllMonitors()
                .Where(x => x.Bounds.Width > 0 && x.Bounds.Height > 0)
                .GroupBy(x => x.DeviceId, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.First())
                .ToList();

            if (monitors.Count == 0)
                return [];

            Rectangle virtualBounds = ScreenMetrics.GetVirtualScreenBounds();
            if (virtualBounds.Width <= 0 || virtualBounds.Height <= 0)
                return [];

            using Bitmap composite = new Bitmap(virtualBounds.Width, virtualBounds.Height, PixelFormat.Format32bppArgb);
            using Graphics graphics = Graphics.FromImage(composite);

            graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighSpeed;
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;

            int capturedCount = 0;

            foreach (MonitorInfo monitor in monitors)
            {
                byte[]? bgra = _windowsGraphicsCaptureService.CaptureMonitorRaw(ScreenMetrics.FindHMonitorById(monitor.DeviceId), out int width, out int height);
                if (bgra == null || width <= 0 || height <= 0)
                {
                    Console.Error.WriteLine($"[Screenshot] Could not capture monitor {monitor.DeviceId}");
                    continue;
                }

                GCHandle pin = GCHandle.Alloc(bgra, GCHandleType.Pinned);
                try
                {
                    // Format32bppRgb: the desktop is opaque, ignore whatever the
                    // capture put in the alpha byte so the result isnt transparent.
                    using Bitmap monitorBitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppRgb, pin.AddrOfPinnedObject());

                    Rectangle destination = new Rectangle(
                        monitor.Bounds.X - virtualBounds.X,
                        monitor.Bounds.Y - virtualBounds.Y,
                        monitor.Bounds.Width,
                        monitor.Bounds.Height);

                    graphics.DrawImage(monitorBitmap, destination, 0, 0, width, height, GraphicsUnit.Pixel);
                    capturedCount++;
                }
                finally
                {
                    pin.Free();
                }
            }

            if (capturedCount == 0)
                return [];

            return Compress(composite, screenshotFormat, jpegQuality);
        }

        /// <summary>
        /// Pixels with no encode step, for the matcher. LockBits hands back the buffer the bitmap
        /// already owns, so this is one screen copy and one memcpy.
        /// </summary>
        public byte[] Encode(RawImage image, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            if (image.IsEmpty)
                return [];

            return Compress(Pack(image), image.Width, image.Height, screenshotFormat, jpegQuality);
        }

        public RawImage CaptureRaw(Rectangle rect)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
                return new RawImage();

            using Bitmap bmp = CaptureGraphics(rect, ScreenshotFormatEnum.RAW, 100);
            return ToRawImage(bmp);
        }

        public RawImage Decode(byte[] encoded)
        {
            if (encoded.Length == 0)
                return new RawImage();

            using MemoryStream stream = new MemoryStream(encoded);
            using Bitmap bmp = new Bitmap(stream);
            return ToRawImage(bmp);
        }

        // Locked as 32bpp ARGB whatever the bitmap holds, so a decoded file comes out laid out as a capture does.
        private static RawImage ToRawImage(Bitmap bmp)
        {
            BitmapData data = bmp.LockBits(
                new Rectangle(0, 0, bmp.Width, bmp.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);

            try
            {
                byte[] pixels = new byte[data.Stride * data.Height];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);

                return new RawImage
                {
                    Pixels = pixels,
                    Width = bmp.Width,
                    Height = bmp.Height,
                    Stride = data.Stride,
                };
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        private static Bitmap CaptureGraphics(Rectangle rect, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            Bitmap bmp = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
            using Graphics graphics = Graphics.FromImage(bmp);

            // These flags shave meaningful time off large captures
            graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighSpeed;
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;

            graphics.CopyFromScreen(rect.X, rect.Y, 0, 0, rect.Size, CopyPixelOperation.SourceCopy);
            return bmp;
        }

        private static byte[] Compress(Bitmap bmp, ScreenshotFormatEnum format, int jpegQuality)
        {
            if (format == ScreenshotFormatEnum.RAW)
                throw new NotSupportedException(
                    "RAW is not an encoded format. Use CaptureRaw to get pixels, or ask for PNG or JPEG.");

            int pixelCount = bmp.Width * bmp.Height;
            int initialCapacity = format == ScreenshotFormatEnum.JPEG
                ? pixelCount / 4   // JPEG: ~2 bits/pixel → /4 bytes is generous
                : pixelCount / 2;  // PNG:  harder to predict, raw/2 is a safe over-estimate
            using MemoryStream ms = new MemoryStream(initialCapacity);


            if (format == ScreenshotFormatEnum.PNG)
            {
                bmp.Save(ms, ImageFormat.Png);
            }
            else
            {
                ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                EncoderParameters ep = new EncoderParameters(1)
                {
                    Param = { [0] = new EncoderParameter(Encoder.Quality, (long)jpegQuality) }
                };
                bmp.Save(ms, codec, ep);
            }

            return ms.ToArray();
        }

        /// <summary>A capture row can be padded, and the bitmap wrapper below expects rows back to back.</summary>
        private static byte[] Pack(RawImage image)
        {
            int rowBytes = image.Width * 4;
            if (image.Stride == rowBytes)
                return image.Pixels;

            byte[] packed = new byte[rowBytes * image.Height];
            for (int row = 0; row < image.Height; row++)
                Buffer.BlockCopy(image.Pixels, row * image.Stride, packed, row * rowBytes, rowBytes);

            return packed;
        }

        private static byte[] Compress(byte[] bgra, int width, int height, ScreenshotFormatEnum format, int jpegQuality)
        {
            if (format == ScreenshotFormatEnum.RAW)
                throw new NotSupportedException("RAW is not an encoded format. Use CaptureRaw to get pixels, or ask for PNG or JPEG.");

            GCHandle pin = GCHandle.Alloc(bgra, GCHandleType.Pinned);
            try
            {
                using Bitmap bmp = new Bitmap(width, height, width * 4, PixelFormat.Format32bppArgb, pin.AddrOfPinnedObject());
                using MemoryStream ms = new MemoryStream(bgra.Length / 3); // good initial size

                if (format == ScreenshotFormatEnum.PNG)
                {
                    bmp.Save(ms, ImageFormat.Png);
                }
                else
                {
                    ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                    EncoderParameters ep = new EncoderParameters(1)
                    {
                        Param = { [0] = new EncoderParameter(Encoder.Quality, jpegQuality) }
                    };
                    bmp.Save(ms, codec, ep);
                }
                return ms.ToArray();
            }
            finally
            {
                pin.Free();
            }
        }
    }
}
