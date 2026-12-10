using Core.Models.Business;
using Core.Ports;
using System.Drawing;

namespace Platform.Linux.Accessibility
{
    /// <summary>
    /// Stands in until phase 16.1 reads a browser's tabs through AT-SPI: finds none and refuses to
    /// pick one.
    /// </summary>
    public sealed class BrowserTabService : IBrowserTabService
    {
        private const string NOT_ON_LINUX_YET = "Choosing a browser tab is not available on Linux yet.";

        public string? FrontAddress(WindowHandle window)
        {
            return null;
        }

        public Rectangle PageBounds(WindowHandle window)
        {
            return Rectangle.Empty;
        }

        public int TabCount(WindowHandle window)
        {
            return 0;
        }

        public int FrontTab(WindowHandle window)
        {
            return -1;
        }

        public bool SelectTab(WindowHandle window, int index)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }
    }
}
