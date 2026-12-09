using Core.Models.Business;
using Core.Ports;
using System.Drawing;

namespace Platform.Linux.Accessibility
{
    /// <summary>
    /// Stands in until phase 16.3 asks AT-SPI: finds nothing under any point.
    /// </summary>
    public sealed class AccessibleElementService : IAccessibleElementService
    {
        public AccessibleElement? ElementAt(Point point)
        {
            return null;
        }
    }
}
