using System.Drawing;
using Core.Models.Business;
using Core.Ports;
using Shouldly;
using Xunit;

namespace Tests.Shared.Ports
{
    /// <summary>
    /// What Business counts on from the tabs of any browser. Each system's service passes these on a window
    /// that answers as a browser's does, and so does the fake that stands in for it.
    /// </summary>
    public abstract class BaseBrowserTabServiceTests
    {
        private static readonly string[] ADDRESSES = ["one.org", "two.org", "three.org"];

        /// <summary>A browser's window with a tab for each address and this one in front, and the service that reads it.</summary>
        protected abstract Task<(IBrowserTabService Tabs, WindowHandle Window)> OpenAsync(int front, params string[] addresses);

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public async Task A_window_says_the_address_of_its_front_tab_and_where_its_page_is(int front)
        {
            (IBrowserTabService tabs, WindowHandle window) = await OpenAsync(front, ADDRESSES);

            BrowserWindow read = tabs.Read(window);

            (read.Address, read.TabCount, read.FrontTab).ShouldBe((ADDRESSES[front], 3, front));
            (read.Page.Width > 0 && read.Page.Height > 0).ShouldBeTrue();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        public async Task A_tab_is_brought_to_the_front_by_its_place_in_the_strip(int index)
        {
            (IBrowserTabService tabs, WindowHandle window) = await OpenAsync(1, ADDRESSES);

            tabs.SelectTab(window, index).ShouldBeTrue();

            BrowserWindow read = tabs.Read(window);
            (read.Address, read.TabCount, read.FrontTab).ShouldBe((ADDRESSES[index], 3, index));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(3)]
        public async Task A_place_the_strip_does_not_have_leaves_the_front_tab(int index)
        {
            (IBrowserTabService tabs, WindowHandle window) = await OpenAsync(1, ADDRESSES);

            tabs.SelectTab(window, index).ShouldBeFalse();

            tabs.Read(window).FrontTab.ShouldBe(1);
        }

        [Fact]
        public async Task No_window_has_nothing_to_read()
        {
            (IBrowserTabService tabs, _) = await OpenAsync(0, ADDRESSES);

            BrowserWindow read = tabs.Read(WindowHandle.None);

            (read.Address, read.Page, read.TabCount, read.FrontTab).ShouldBe((null, Rectangle.Empty, 0, -1));
            tabs.SelectTab(WindowHandle.None, 0).ShouldBeFalse();
        }
    }
}
