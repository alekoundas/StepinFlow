using System.Drawing;

using Core.Helpers;
using Core.Models.Business;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>A screenshot the size asked for, and nothing in it until a test puts something on the screen.</summary>
    public sealed class FakeScreenshotService : IScreenshotService
    {
        public List<Rectangle> Captured { get; } = new List<Rectangle>();

        /// <summary>What the screen shows, from 0,0.</summary>
        public RawImage? Screen { get; set; }

        public RawImage Capture(Rectangle bounds)
        {
            Captured.Add(bounds);
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return new RawImage();

            RawImage screenshot = new RawImage { Width = bounds.Width, Height = bounds.Height, Stride = bounds.Width * 4, Pixels = new byte[bounds.Width * bounds.Height * 4] };
            if (Screen != null)
                RawImageHelper.Paste(screenshot, bounds, Screen, new Rectangle(0, 0, Screen.Width, Screen.Height));

            return screenshot;
        }
    }
}
