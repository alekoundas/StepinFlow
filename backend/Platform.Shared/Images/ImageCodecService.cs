using Core.Enums;
using Core.Models.Business;
using Core.Ports;
using OpenCvSharp;

namespace Platform.Shared.Images
{
    /// <summary>
    /// PNG and JPEG through OpenCV. PNG keeps OpenCV's fast default: about twice GDI+'s size, in
    /// two thirds of its time.
    /// </summary>
    internal sealed class ImageCodecService : IImageCodecService
    {
        private const int BYTES_PER_PIXEL = 4;

        public byte[] Encode(RawImage image, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            if (image.IsEmpty)
                return [];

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

        public byte[]? FlattenErasedPixels(byte[] png)
        {
            try
            {
                using Mat decoded = Cv2.ImDecode(png, ImreadModes.Unchanged);
                if (decoded.Empty())
                    return null;

                if (decoded.Channels() != 4)
                    return decoded.ImEncode(".png");

                using Mat colour = new Mat();
                Cv2.CvtColor(decoded, colour, ColorConversionCodes.BGRA2BGR);

                // Only the fully erased pixels. A threshold rather than an inverted alpha, because
                // inverting turns a half transparent pixel fully white, and those were part of the
                // search - at less weight, but they were there.
                using Mat alpha = decoded.ExtractChannel(3);
                using Mat erased = new Mat();
                Cv2.Threshold(alpha, erased, 0, 255, ThresholdTypes.BinaryInv);

                colour.SetTo(Scalar.All(255), erased);

                return colour.ImEncode(".png");
            }
            catch (Exception)
            {
                return null;
            }
        }

        public byte[] Downscale(byte[] jpeg, int maxEdge, int quality)
        {
            using Mat decoded = Cv2.ImDecode(jpeg, ImreadModes.Color);
            if (decoded.Empty())
                return jpeg;

            int longest = Math.Max(decoded.Width, decoded.Height);
            if (longest <= maxEdge)
                return jpeg;

            double scale = (double)maxEdge / longest;

            using Mat resized = new Mat();
            Cv2.Resize(decoded, resized, new Size(0, 0), scale, scale, InterpolationFlags.Area);

            return resized.ImEncode(".jpg", [(int)ImwriteFlags.JpegQuality, quality]);
        }

        public byte[]? Thumbnail(byte[] png, int maxEdge)
        {
            try
            {
                using Mat decoded = Cv2.ImDecode(png, ImreadModes.Unchanged);
                if (decoded.Empty())
                    return null;

                int longest = Math.Max(decoded.Width, decoded.Height);
                if (longest <= maxEdge)
                    return png;

                double scale = (double)maxEdge / longest;

                using Mat resized = new Mat();
                Cv2.Resize(decoded, resized, new Size(0, 0), scale, scale, InterpolationFlags.Area);

                return resized.ImEncode(".png");
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
