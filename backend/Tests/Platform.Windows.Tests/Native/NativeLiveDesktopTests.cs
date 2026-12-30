using System.Drawing;
using Core.Models.Business;
using Platform.Windows.Native;
using Platform.Windows.Windowing;

namespace Platform.Windows.Tests.Native
{
    /// <summary>
    /// The window in front of the person at the PC, looked at and not changed. A desktop nobody sees has
    /// none, so the trait leaves this out unless -p:Desktop=true asks.
    /// </summary>
    [Trait("Category", "Desktop")]
    public sealed class NativeLiveDesktopTests
    {
        private readonly WindowService _windows = new WindowService();

        // Win32 reports physical pixels only to a per-monitor aware process, as the app is.
        public NativeLiveDesktopTests()
        {
            NativeScreenMetrics.EnablePerMonitorDpiAwareness();
        }

        [Fact]
        public void The_window_in_front_holds_its_client_area()
        {
            TopLevelWindow front = _windows.GetWindowInFront();

            front.Handle.IsValid.ShouldBeTrue();
            Rectangle whole = _windows.GetWindowBounds(front.Handle, ignoreWindowBorders: false);
            Rectangle client = _windows.GetWindowBounds(front.Handle, ignoreWindowBorders: true);
            whole.IsEmpty.ShouldBeFalse();
            whole.Contains(client).ShouldBeTrue();
        }
    }
}
