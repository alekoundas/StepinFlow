using System.Drawing;

using Core.Enums;
using Core.Models.Business;
using Core.Ports;

namespace Business.Tests.Fakes
{
    public sealed class FakeImageCodecService : IImageCodecService
    {
        // Not a picture: one byte, so a test can tell an encoded image from none.
        public List<RawImage> Encoded { get; } = new List<RawImage>();

        public byte[] Encode(RawImage image, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            lock (Encoded)
                Encoded.Add(image);

            return [1];
        }

        /// <summary>What every decode gives back: a blank image this size.</summary>
        public Size DecodedSize { get; set; } = new Size(800, 600);

        public RawImage Decode(byte[] encoded)
        {
            return new RawImage { Width = DecodedSize.Width, Height = DecodedSize.Height, Stride = DecodedSize.Width * 4, Pixels = new byte[DecodedSize.Width * DecodedSize.Height * 4] };
        }
    }
}
