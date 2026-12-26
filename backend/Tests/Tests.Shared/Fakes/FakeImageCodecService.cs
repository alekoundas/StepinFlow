using System.Drawing;

using Core.Enums;
using Core.Models.Business;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>
    /// Encodes nothing: what it gives back is one byte, the picture's number among those encoded, from 1.
    /// So a test can tell which picture it got.
    /// </summary>
    public sealed class FakeImageCodecService : IImageCodecService
    {
        public List<RawImage> Encoded { get; } = new List<RawImage>();

        /// <summary>What an encoded picture decodes to. One that is not here is a blank image of DecodedSize.</summary>
        public Dictionary<byte[], RawImage> Decoded { get; } = new Dictionary<byte[], RawImage>();
        public Size DecodedSize { get; set; } = new Size(800, 600);

        /// <summary>The longest edge each picture was asked down to. The picture comes back as it was.</summary>
        public List<int> DownscaledTo { get; } = new List<int>();

        /// <summary>Each picture a thumbnail was asked of. The thumbnail is the picture with a 9 on the end.</summary>
        public List<byte[]> Thumbnailed { get; } = new List<byte[]>();

        public byte[] Encode(RawImage image, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            lock (Encoded)
            {
                Encoded.Add(image);
                return [(byte)Encoded.Count];
            }
        }

        public RawImage Decode(byte[] encoded)
        {
            if (Decoded.TryGetValue(encoded, out RawImage? image))
                return image;

            return new RawImage { Width = DecodedSize.Width, Height = DecodedSize.Height, Stride = DecodedSize.Width * 4, Pixels = new byte[DecodedSize.Width * DecodedSize.Height * 4] };
        }

        public byte[] Downscale(byte[] jpeg, int maxEdge, int quality)
        {
            DownscaledTo.Add(maxEdge);
            return jpeg;
        }

        public byte[]? Thumbnail(byte[] png, int maxEdge)
        {
            Thumbnailed.Add(png);
            return [.. png, 9];
        }

        /// <summary>The picture with an 8 on the end. An empty one cannot be read.</summary>
        public byte[]? FlattenErasedPixels(byte[] png)
        {
            if (png.Length == 0)
                return null;

            return [.. png, 8];
        }
    }
}
