using Core.Enums;
using Core.Models.Business;
using Core.Ports;

namespace Transport.Tests.Fakes
{
    /// <summary>
    /// Decoding looks the bytes up in Decoded, and encoding hands the pixels back unchanged, so a
    /// test reads exactly what was cut.
    /// </summary>
    public sealed class FakeImageCodecService : IImageCodecService
    {
        public Dictionary<byte[], RawImage> Decoded { get; } = new Dictionary<byte[], RawImage>();

        public byte[] Encode(RawImage image, ScreenshotFormatEnum screenshotFormat, int jpegQuality)
        {
            return image.Pixels;
        }

        public RawImage Decode(byte[] encoded)
        {
            return Decoded[encoded];
        }

        public byte[]? FlattenErasedPixels(byte[] png)
        {
            throw new NotImplementedException();
        }

        public byte[] Downscale(byte[] jpeg, int maxEdge, int quality)
        {
            throw new NotImplementedException();
        }

        public byte[]? Thumbnail(byte[] png, int maxEdge)
        {
            throw new NotImplementedException();
        }
    }
}
