using System.Drawing;

using Core.Models.Business;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>Browser windows, each with its tabs' addresses and the one in front, and the page that tab shows.</summary>
    public sealed class FakeBrowserTabService : IBrowserTabService
    {
        private readonly Dictionary<WindowHandle, List<string>> _tabs = new Dictionary<WindowHandle, List<string>>();
        private readonly Dictionary<WindowHandle, int> _front = new Dictionary<WindowHandle, int>();

        public Rectangle Page { get; set; } = new Rectangle(0, 120, 1280, 680);

        /// <summary>How many reads come before the page, as the first of a browser does.</summary>
        public int ReadsWithoutPage { get; set; }

        /// <summary>Each window read, in order.</summary>
        public List<WindowHandle> Reads { get; } = new List<WindowHandle>();

        /// <summary>Each tab brought to the front, as "window:index".</summary>
        public List<string> Selected { get; } = new List<string>();

        public FakeBrowserTabService With(WindowHandle window, int front, params string[] addresses)
        {
            _tabs[window] = addresses.ToList();
            _front[window] = front;
            return this;
        }

        public BrowserWindow Read(WindowHandle window)
        {
            Reads.Add(window);
            if (!_tabs.TryGetValue(window, out List<string>? tabs))
                return new BrowserWindow();

            Rectangle page = Page;
            if (Reads.Count <= ReadsWithoutPage)
                page = Rectangle.Empty;

            return new BrowserWindow { Address = tabs[_front[window]], Page = page, TabCount = tabs.Count, FrontTab = _front[window] };
        }

        public bool SelectTab(WindowHandle window, int index)
        {
            if (!_tabs.TryGetValue(window, out List<string>? tabs) || index < 0 || index >= tabs.Count)
                return false;

            _front[window] = index;
            Selected.Add($"{window.Value}:{index}");
            return true;
        }

        /// <summary>What Ctrl+W does: the tab in front goes, and the one before it comes to the front.</summary>
        public void CloseFront(WindowHandle window)
        {
            List<string> tabs = _tabs[window];
            tabs.RemoveAt(_front[window]);
            _front[window] = Math.Max(0, _front[window] - 1);
        }
    }
}
