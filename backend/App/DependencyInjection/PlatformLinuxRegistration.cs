using Core.Ports;
using Microsoft.Extensions.DependencyInjection;

using Platform.Linux.Accessibility;
using Platform.Linux.Input;
using Platform.Linux.Screen;
using Platform.Linux.Shell;
using Platform.Linux.SystemActions;
using Platform.Linux.Windowing;

namespace App.DependencyInjection
{
    /// <summary>
    /// Linux portal implementations registration.
    /// </summary>
    internal static class PlatformLinuxRegistration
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
        }
    }
}
