using System.Drawing;

using Core.Models.Business;
using Core.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>A screenshot the size asked for, and nothing in it. The matcher is faked too.</summary>
    public sealed class FakeScreenshotService : IScreenshotService
    {
        public List<Rectangle> Captured { get; } = new List<Rectangle>();

        public RawImage Capture(Rectangle bounds)
        {
            Captured.Add(bounds);
            return new RawImage { Width = bounds.Width, Height = bounds.Height, Stride = bounds.Width * 4, Pixels = new byte[bounds.Width * bounds.Height * 4] };
        }
    }
}
