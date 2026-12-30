using Core.Models.Business;
using Core.Ports;
using Tests.Shared.Fakes;
using Tests.Shared.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The browser the other tests are given has its tabs as each system reads them.</summary>
    public sealed class FakeBrowserTabServiceTests : BaseBrowserTabServiceTests
    {
        protected override Task<(IBrowserTabService Tabs, WindowHandle Window)> OpenAsync(int front, params string[] addresses)
        {
            WindowHandle window = new WindowHandle(7);
            IBrowserTabService tabs = new FakeBrowserTabService().With(window, front, addresses);

            return Task.FromResult((tabs, window));
        }
    }
}
