using Core.Ports;
using Microsoft.Extensions.DependencyInjection;

using Platform.Shared.Input;

using Platform.Windows.Accessibility;
using Platform.Windows.Input;
using Platform.Windows.Screen;
using Platform.Windows.Shell;
using Platform.Windows.SystemActions;
using Platform.Windows.Windowing;

namespace App.DependencyInjection
{
    /// <summary>
    /// Windows portal implementations registration.
    /// </summary>
    internal static class PlatformWindowsRegistration
    {
        public static void Register(IServiceCollection services)
        {
            services.AddSingleton<IMouseService, MouseService>();
            services.AddSingleton<IInputSimulatorService, InputSimulatorService>();
            services.AddSingleton<IScreenshotService, ScreenshotService>();
            services.AddSingleton<IScreenService, ScreenService>();
            services.AddSingleton<IWindowService, WindowService>();
            services.AddSingleton<ISystemActionService, SystemActionService>();
            services.AddSingleton<IProcessService, ProcessService>();
            services.AddSingleton<IShellService, ShellService>();
            services.AddSingleton<IAccessibleElementService, AccessibleElementService>();
            services.AddSingleton<IBrowserTabService, BrowserTabService>();
            services.AddSingleton<IWindowsGraphicsCaptureService, WindowsGraphicsCaptureService>();
        }
    }
}
