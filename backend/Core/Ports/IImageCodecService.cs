using Core.Enums;
using Core.Models.Business;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)


    /// <summary>
    /// PNG and JPEG to and from the BGRA pixels a capture holds, the same on every system, so a
    /// screenshot adapter only produces pixels. It also makes an encoded picture smaller, and turns
    /// its erased pixels white.
    /// </summary>
    public interface IImageCodecService
    {
        /// <summary>JPEG drops the alpha.</summary>
        byte[] Encode(RawImage image, ScreenshotFormatEnum screenshotFormat, int jpegQuality);

        /// <summary>A PNG or JPEG back to pixels, laid out as a capture is, whatever the file holds.</summary>
        RawImage Decode(byte[] encoded);

        /// <summary>
        /// Fully erased pixels turned white, so a template image can be shown to a model that has
        /// been told what white means. Null when the bytes are not a readable image.
        ///
        /// Stays PNG: a template is all hard edges and JPEG rings around them.
        /// </summary>
        byte[]? FlattenErasedPixels(byte[] png);

        /// <summary>
        /// Re-encodes so the longest edge is at most <paramref name="maxEdge"/>, returning the
        /// original when it already is. How large is the caller's decision; doing it is not.
        /// </summary>
        byte[] Downscale(byte[] jpeg, int maxEdge, int quality);

        /// <summary>
        /// A template image small enough for a list to show, its longest edge at most
        /// <paramref name="maxEdge"/>. Stays PNG with its erased pixels; the original when it is
        /// already that small, null when the bytes are not a readable image.
        /// </summary>
        byte[]? Thumbnail(byte[] png, int maxEdge);
    }
}
