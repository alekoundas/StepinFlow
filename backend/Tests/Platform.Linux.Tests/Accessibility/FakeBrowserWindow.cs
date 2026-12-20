using System.Drawing;

namespace Platform.Linux.Tests.Accessibility
{
    /// <summary>A window of the fake browser: its tabs in strip order, and the one in front.</summary>
    public sealed class FakeBrowserWindow
    {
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

        public string Title
        {
            get { return Titles[Front] + " — Mozilla Firefox"; }
        }
    }
}
