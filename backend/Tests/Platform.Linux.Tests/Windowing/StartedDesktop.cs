using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Windowing;

namespace Platform.Linux.Tests.Windowing
{
    /// <summary>A test's desktop: a bus, the window manager on it, and StepinFlow's end of both.</summary>
    public sealed class StartedDesktop : IAsyncDisposable
    {
        private readonly TestBus _bus;
        private readonly IDisposable _windowManager;

        public StartedDesktop(TestBus bus, IDisposable windowManager, CountedScript script, LinuxWindowService windows)
        {
            _bus = bus;
            _windowManager = windowManager;
            Script = script;
            Windows = windows;
        }

        public LinuxWindowService Windows { get; }
        public CountedScript Script { get; }

        /// <summary>The front one of those that match, as an area finds its window, or none.</summary>
        public WindowHandle FindWindow(WindowQuery query)
        {
            SystemWindow? window = Windows.ListWindows().FirstOrDefault(x => WindowNameMatchHelper.Matches(x, query));
            if (window == null)
                return WindowHandle.None;

            return window.Handle;
        }

        public WindowHandle WindowTitled(string title)
        {
            return FindWindow(new WindowQuery { TitlePattern = title, TitleMatchMode = TitleMatchModeEnum.EQUALS });
        }

        public async ValueTask DisposeAsync()
        {
            Script.Dispose();
            _windowManager.Dispose();
            await _bus.DisposeAsync();
        }
    }
}
