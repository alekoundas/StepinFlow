using Core.Models.Business;

namespace Core.Ports
{
    /// <summary>
    /// The tabs of a browser window, read the way a screen reader reads them: its address bar, its
    /// tab strip and the page in front.
    ///
    /// Only the front tab says its address, so finding one behind means bringing each to the front
    /// in turn. Which tab is wanted is <see cref="Helpers.TabAddressHelper"/>'s to decide.
    /// </summary>
    public interface IBrowserTabService
    {
        /// <summary>
        /// What the window shows now. A browser describes its page only once something has asked, so
        /// the first read of one can have its address and no page yet.
        /// </summary>
        BrowserWindow Read(WindowHandle window);

        /// <summary>Brings a tab to the front, by where it is in the strip.</summary>
        bool SelectTab(WindowHandle window, int index);
    }
}
