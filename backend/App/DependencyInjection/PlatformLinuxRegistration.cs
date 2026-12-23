using Core.Ports;
using Microsoft.Extensions.DependencyInjection;

using Platform.Linux.Accessibility;
using Platform.Linux.Input;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Screen;
using Platform.Linux.Shell;
using Platform.Linux.SystemActions;
using Platform.Linux.SystemPermission;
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
            // The one RemoteDesktop session the screenshots and the presses share; SystemPermissionService opens it for desktop control.
            services.AddSingleton<RemoteDesktopSession>();

            services.AddSingleton<ProcessTable>();

            // On Wayland only the window manager sees every program's windows, and each desktop's has a way of its own to ask it.
            if (LinuxDesktop.IsGnome())
                services.AddSingleton<IWindowScript, GnomeExtension>();
            else
                services.AddSingleton<IWindowScript, KWinScript>();

            // Text is typed on the active layout, which KWin tells any program and GNOME only its settings.
            if (LinuxDesktop.IsGnome())
                services.AddSingleton<IActiveLayout, GnomeActiveLayout>();
            else
                services.AddSingleton<IActiveLayout, KdeActiveLayout>();

            // One for both, as a handle is a place in its list. The tab service asks it for a window's title, which the port does not give.
            services.AddSingleton<LinuxWindowService>();
            services.AddSingleton<IWindowService>(x => x.GetRequiredService<LinuxWindowService>());
            services.AddSingleton<IShellService, ShellService>();
            services.AddSingleton<IMouseService, MouseService>();
            services.AddSingleton<IScreenService, ScreenService>();
            services.AddSingleton<IProcessService, ProcessService>();
            services.AddSingleton<IBrowserTabService, BrowserTabService>();
            services.AddSingleton<IScreenshotService, ScreenshotService>();
            services.AddSingleton<ISystemActionService, SystemActionService>();
            services.AddSingleton<IInputSimulatorService, InputSimulatorService>();
            services.AddSingleton<IKeyTextService, KeyTextService>();
            services.AddSingleton<ISystemPermissionService, SystemPermissionService>();
            services.AddSingleton<IAccessibleElementService, AccessibleElementService>();
        }
    }
}
