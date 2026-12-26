using Core.Ports;
using Core.Models.Business;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Platform.Windows.Screen
{
    /// <summary>
    /// Screenshots through GDI, of the screen as it shows: a window comes with whatever covers it.
    /// </summary>
    internal sealed class ScreenshotService : IScreenshotService
    {
        public RawImage Capture(Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return new RawImage();

            using Bitmap bmp = CaptureGraphics(bounds);
            return ToRawImage(bmp);
        }


        // ================================================================
        // Private methods
        // ================================================================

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

        private static Bitmap CaptureGraphics(Rectangle rect)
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
    }
}
