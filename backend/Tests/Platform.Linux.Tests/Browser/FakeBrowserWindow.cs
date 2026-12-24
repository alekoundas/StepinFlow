using System.Drawing;

namespace Platform.Linux.Tests.Browser
{
    /// <summary>A window of the fake browser: its tabs in strip order, and the one in front.</summary>
    public sealed class FakeBrowserWindow
    {
        /// <summary>How far the browser paints around its window.</summary>
        public const int SHADOW_X = 26;
        public const int SHADOW_Y = 23;

        public List<string> Titles { get; set; } = new List<string>();

        /// <summary>Each tab's, as Firefox's address bar shows it: without https://.</summary>
        public List<string> Addresses { get; set; } = new List<string>();

        public int Front { get; set; }

        /// <summary>Whether its tab strip can choose a tab. Where it cannot, a tab is pressed.</summary>
        public bool CanSelect { get; set; } = true;

        /// <summary>A Flatpak's is not the one its program has on the accessibility bus.</summary>
        public int ProcessId { get; set; } = Environment.ProcessId;

        /// <summary>Where the window manager has it, in its logical space.</summary>
        public RectangleF Place { get; set; } = new RectangleF(100, 20, 1280, 1000);

        /// <summary>How many of the screen's pixels its monitor has to one of the desktop's.</summary>
        public int Scale { get; set; } = 1;

        /// <summary>What the browser adds to the title on the accessibility bus, as Chrome does its profile.</summary>
        public string AddedToTitle { get; set; } = string.Empty;

        public string Title
        {
            get { return Titles[Front] + " — Mozilla Firefox"; }
        }

        public RectangleF Surface
        {
            get { return RectangleF.Inflate(Place, SHADOW_X, SHADOW_Y); }
        }
    }
}
