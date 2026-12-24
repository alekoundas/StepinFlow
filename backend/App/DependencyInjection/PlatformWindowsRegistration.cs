using Core.Ports;
using Microsoft.Extensions.DependencyInjection;

using Platform.Windows.Browser;
using Platform.Windows.Elements;
using Platform.Windows.Input;
using Platform.Windows.Processes;
using Platform.Windows.Screen;
using Platform.Windows.Shell;
using Platform.Windows.SystemActions;
using Platform.Windows.SystemPermission;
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
            services.AddSingleton<IShellService, ShellService>();
            services.AddSingleton<IMousePlatform, MousePlatform>();
            services.AddSingleton<IScreenService, ScreenService>();
            services.AddSingleton<IWindowService, WindowService>();
            services.AddSingleton<IProcessService, ProcessService>();
            services.AddSingleton<IKeyboardPlatform, KeyboardPlatform>();
            services.AddSingleton<IBrowserTabService, BrowserTabService>();
            services.AddSingleton<IScreenshotService, ScreenshotService>();
            services.AddSingleton<ISystemActionService, SystemActionService>();
            services.AddSingleton<ISystemPermissionService, SystemPermissionService>();
            services.AddSingleton<IAccessibleElementService, AccessibleElementService>();
        }
    }
}
