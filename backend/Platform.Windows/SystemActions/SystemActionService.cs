using Core.Ports;
using Platform.Windows.Native;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Platform.Windows.SystemActions
{
    /// <summary>
    /// Locks and sleeps through an API call, and shuts down through shutdown.exe, which turns on the
    /// privilege a shutdown takes and shows Windows' own notice of it.
    /// </summary>
    internal sealed class SystemActionService : ISystemActionService
    {
        private const int ERROR_NO_SHUTDOWN_IN_PROGRESS = 1116;


        // ================================================================
        // Public methods
        // ================================================================

        public Task<string?> LockAsync(CancellationToken ct)
        {
            if (NativePower.LockWorkStation())
                return Task.FromResult<string?>(null);

            return Task.FromResult<string?>(new Win32Exception().Message);
        }

        // The call itself returns once the PC is awake again.
        public Task<string?> SleepAsync(CancellationToken ct)
        {
            if (NativePower.SetSuspendState(hibernate: false, forceCritical: true, disableWakeEvent: false))
                return Task.FromResult<string?>(null);

            return Task.FromResult<string?>(new Win32Exception().Message);
        }

        // A delay above 0 forces programs closed, as shutdown /s /t always did.
        public async Task<string?> ScheduleShutdownAsync(TimeSpan delay, CancellationToken ct)
        {
            string seconds = Math.Ceiling(delay.TotalSeconds).ToString(CultureInfo.InvariantCulture);

            int error = await ShutdownAsync(["/s", "/t", seconds], ct);
            if (error == 0)
                return null;

            return new Win32Exception(error).Message;
        }

        public async Task<string?> CancelShutdownAsync(CancellationToken ct)
        {
            int error = await ShutdownAsync(["/a"], ct);
            if (error == 0 || error == ERROR_NO_SHUTDOWN_IN_PROGRESS)
                return null;

            return new Win32Exception(error).Message;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Its exit code is the Windows error code, 0 when it did as it was told.
        private static async Task<int> ShutdownAsync(string[] arguments, CancellationToken ct)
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
                await process.StandardOutput.ReadToEndAsync(ct);
                await process.StandardError.ReadToEndAsync(ct);
                await process.WaitForExitAsync(ct);

                return process.ExitCode;
            }
            catch (Win32Exception ex)
            {
                return ex.NativeErrorCode;
            }
        }
    }
}
