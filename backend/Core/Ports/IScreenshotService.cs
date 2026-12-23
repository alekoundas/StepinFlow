using Core.Models.Business;
using System.Drawing;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)

    /// <summary>
    /// Takes screenshots, as pixels. Whoever shows or keeps one encodes it with <see cref="IImageCodecService"/>.
    /// </summary>
    public interface IScreenshotService
    {
        /// <summary>The pixels of a rectangle of the screen, in physical pixels. Empty when the rectangle is.</summary>
        RawImage Capture(Rectangle bounds);
    }
}
