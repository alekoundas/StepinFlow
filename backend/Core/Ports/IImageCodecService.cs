using Core.Enums;
using Core.Models.Business;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)


    /// <summary>
    /// PNG and JPEG to and from the BGRA pixels a capture holds, the same on every system, so a
    /// screenshot adapter only produces pixels.
    /// </summary>
    public interface IImageCodecService
    {
        /// <summary>JPEG drops the alpha. RAW is not an encoding and is refused.</summary>
        byte[] Encode(RawImage image, ScreenshotFormatEnum screenshotFormat, int jpegQuality);

        /// <summary>A PNG or JPEG back to pixels, laid out as a capture is, whatever the file holds.</summary>
        RawImage Decode(byte[] encoded);
    }
}
