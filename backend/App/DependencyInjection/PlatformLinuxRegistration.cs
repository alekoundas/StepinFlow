using Core.Ports;
using Microsoft.Extensions.DependencyInjection;

using Platform.Linux.Accessibility;
using Platform.Linux.DesktopAccess;
using Platform.Linux.Input;
using Platform.Linux.RemoteDesktop;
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
            // The one RemoteDesktop session the screenshots and the presses share; DesktopAccessService opens it.
            services.AddSingleton<RemoteDesktopSession>();

            services.AddSingleton<IShellService, ShellService>();
            services.AddSingleton<IMouseService, MouseService>();
            services.AddSingleton<IScreenService, ScreenService>();
            services.AddSingleton<IWindowService, WindowService>();
            services.AddSingleton<IProcessService, ProcessService>();
            services.AddSingleton<IBrowserTabService, BrowserTabService>();
            services.AddSingleton<IScreenshotService, ScreenshotService>();
            services.AddSingleton<ISystemActionService, SystemActionService>();
            services.AddSingleton<IDesktopAccessService, DesktopAccessService>();
            services.AddSingleton<IInputSimulatorService, InputSimulatorService>();
            services.AddSingleton<IAccessibleElementService, AccessibleElementService>();
        }
    }
}
