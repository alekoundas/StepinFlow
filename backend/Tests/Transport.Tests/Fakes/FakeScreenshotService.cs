using System.Drawing;

using Core.Models.Business;
using Core.Ports;

namespace Transport.Tests.Fakes
{
    /// <summary>One pixel that spells the rectangle asked for, so a test reads which one was captured.</summary>
    public sealed class FakeScreenshotService : IScreenshotService
    {
        public RawImage Capture(Rectangle bounds)
        {
            return new RawImage { Width = 1, Height = 1, Stride = 4, Pixels = [(byte)bounds.X, (byte)bounds.Y, (byte)bounds.Width, (byte)bounds.Height] };
        }
    }
}
