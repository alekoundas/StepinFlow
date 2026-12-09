using Core.Ports;
using Core.Enums;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Platform.Windows.SystemActions
{
    /// <summary>
    /// Windows does these through an API call, and a shutdown through shutdown.exe, which turns on
    /// the privilege a shutdown takes and shows Windows' own notice of it.
    /// </summary>
    public sealed partial class SystemActionService : ISystemActionService
    {

        [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)]
        private static partial IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeoutMs, out IntPtr result);

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool LockWorkStation();

        [LibraryImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetSuspendState(
            [MarshalAs(UnmanagedType.Bool)] bool hibernate,
            [MarshalAs(UnmanagedType.Bool)] bool forceCritical,
            [MarshalAs(UnmanagedType.Bool)] bool disableWakeEvent);


        private const int HWND_BROADCAST = 0xFFFF;
        private const uint WM_SYSCOMMAND = 0x0112;
        private const int SC_MONITORPOWER = 0xF170;

        private const int MONITOR_ON = -1;
        private const int MONITOR_OFF = 2;

        private const uint SMTO_ABORTIFHUNG = 0x0002;


        public void Run(SystemActionTypeEnum action)
        {
            switch (action)
            {
                case SystemActionTypeEnum.LOCK_WORKSTATION:
                    LockWorkStation();
                    break;

                case SystemActionTypeEnum.SLEEP_PC:
                    SetSuspendState(false, true, false);
                    break;

                case SystemActionTypeEnum.MONITOR_OFF:
                    SetMonitorPower(MONITOR_OFF);
                    break;

                case SystemActionTypeEnum.MONITOR_ON:
                    SetMonitorPower(MONITOR_ON);
                    break;
            }
        }


        // A delay above 0 forces programs closed, as shutdown /s /t always did.
        public string? ScheduleShutdown(TimeSpan delay)
        {
            string seconds = ((long)delay.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            return Shutdown("/s", "/t", seconds);
        }

        public string? CancelShutdown()
        {
            return Shutdown("/a");
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static void SetMonitorPower(int state)
        {
            SendMessageTimeout(HWND_BROADCAST, WM_SYSCOMMAND, SC_MONITORPOWER, state, SMTO_ABORTIFHUNG, 1000, out _);
        }

        // Its exit code is the Windows error code, 1116 for nothing to call off, whose message says why.
        private static string? Shutdown(params string[] arguments)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "shutdown.exe",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            foreach (string argument in arguments)
                startInfo.ArgumentList.Add(argument);

            try
            {
                using Process process = new Process { StartInfo = startInfo };
                process.Start();
                process.StandardOutput.ReadToEnd();
                process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode == 0)
                    return null;

                return new Win32Exception(process.ExitCode).Message;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        
    }
}
