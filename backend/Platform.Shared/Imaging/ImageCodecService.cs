using Core.Enums;
using Core.Models.Business;
using Core.Ports;
using OpenCvSharp;

namespace Platform.Shared.Imaging
{
    /// <summary>
    /// PNG and JPEG through OpenCV. PNG keeps OpenCV's fast default: about twice GDI+'s size, in
    /// two thirds of its time.
    /// </summary>
    public sealed class ImageCodecService : IImageCodecService
    {
        private const int BYTES_PER_PIXEL = 4;

        public byte[] Encode(RawImage image, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            if (image.IsEmpty)
                return [];

            if (screenshotFormat == ScreenshotFormatEnum.RAW)
                throw new NotSupportedException("RAW is not an encoded format. Use CaptureRaw to get pixels, or ask for PNG or JPEG.");

            using Mat bgra = Mat.FromPixelData(image.Height, image.Width, MatType.CV_8UC4, image.Pixels, image.Stride);

            if (screenshotFormat == ScreenshotFormatEnum.PNG)
                return bgra.ImEncode(".png");

            using Mat bgr = bgra.CvtColor(ColorConversionCodes.BGRA2BGR);
            return bgr.ImEncode(".jpg", [(int)ImwriteFlags.JpegQuality, jpegQuality]);
        }

        public RawImage Decode(byte[] encoded)
        {
            if (encoded.Length == 0)
                return new RawImage();

            // Unchanged keeps the alpha the template eraser writes.
            using Mat decoded = Cv2.ImDecode(encoded, ImreadModes.Unchanged);
            if (decoded.Empty())
                throw new ArgumentException("The bytes are not a PNG or JPEG.", nameof(encoded));

            if (decoded.Depth() == MatType.CV_16U)
                decoded.ConvertTo(decoded, MatType.CV_8U, 1d / 257d);

            if (decoded.Channels() == 1)
                Cv2.CvtColor(decoded, decoded, ColorConversionCodes.GRAY2BGRA);
            else if (decoded.Channels() == 3)
                Cv2.CvtColor(decoded, decoded, ColorConversionCodes.BGR2BGRA);

            return new RawImage
            {
                Pixels = decoded.AsSpan<byte>().ToArray(),
                Width = decoded.Width,
                Height = decoded.Height,
                Stride = decoded.Width * BYTES_PER_PIXEL,
            };
        }
    }
}
