using Core.Models.Business;
using Core.Ports;
using Tests.Shared.Fakes;
using Tests.Shared.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The windows the other tests are given do what those of each system do.</summary>
    public sealed class FakeWindowServiceTests : BaseWindowServiceTests
    {
        protected override Task<IWindowService> OpenAsync(params TestWindow[] windows)
        {
            FakeWindowService service = new FakeWindowService();

            // It is given the front one first.
            for (int i = windows.Length - 1; i >= 0; i--)
            {
                WindowHandle handle = new WindowHandle(i + 1);
                service.With(handle, "notes", windows[i].Title, processId: i + 100);
                service.ResizeWindow(handle, windows[i].Place.Width, windows[i].Place.Height, ignoreWindowBorders: false);
                service.MoveWindow(handle, windows[i].Place.X, windows[i].Place.Y);

                if (windows[i].IsMinimised)
                    service.Minimised.Add(handle);
            }

            service.KeepsItsSize = windows.Any(x => x.IsFixedSize);
            service.ClosesWhenAsked = !windows.Any(x => x.AsksBeforeClosing);
            return Task.FromResult<IWindowService>(service);
        }
    }
}
