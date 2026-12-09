using System.Diagnostics;

using Core.Ports;

namespace Platform.Windows.SystemActions
{
    /// <summary>
    /// The process table, which .NET exposes the same way on every OS. It lives here rather than in
    /// Business because ending someone else's program is touching the machine, whoever asks.
    /// </summary>
    public sealed class ProcessService : IProcessService
    {
        // Each owns the windows of programs other than itself: File Explorer's, and the store apps'.
        private static readonly string[] SharedHosts = ["explorer", "ApplicationFrameHost"];

        public bool Kill(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);

                if (SharedHosts.Contains(process.ProcessName, StringComparer.OrdinalIgnoreCase))
                    return false;

                process.Kill(entireProcessTree: true);
                return true;
            }
            catch (ArgumentException)
            {
                // Not running, so already gone.
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool IsRunning(string name)
        {
            Process[] processes = Process.GetProcessesByName(ProgramName(name));

            foreach (Process process in processes)
                process.Dispose();

            return processes.Length > 0;
        }

        // As taskkill /F did: every process of the name, and none of what they started.
        public string? KillAll(string name)
        {
            Process[] processes = Process.GetProcessesByName(ProgramName(name));
            int refused = 0;
            string reason = string.Empty;

            foreach (Process process in processes)
            {
                try
                {
                    process.Kill();
                }
                catch (InvalidOperationException)
                {
                    // Exited already.
                }
                catch (Exception ex)
                {
                    refused++;
                    reason = ex.Message;
                }
                finally
                {
                    process.Dispose();
                }
            }

            if (refused == 0)
                return null;

            return $"{refused} of the {processes.Length} processes named {name} would not end: {reason}";
        }

        public string? Launch(string program, string arguments, string workingDirectory)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = program,
                Arguments = arguments,
                UseShellExecute = true,
            };

            if (!string.IsNullOrWhiteSpace(workingDirectory))
                startInfo.WorkingDirectory = workingDirectory;

            try
            {
                // Null when the shell handed it to an instance already running, which still started it.
                Process.Start(startInfo)?.Dispose();
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        public string? GetExecutablePath(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                return process.MainModule?.FileName;
            }
            catch (Exception)
            {
                return null;
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // A process is named by its program without .exe, which a step may give either way.
        private static string ProgramName(string name)
        {
            string trimmed = name.Trim();

            if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return trimmed[..^4];

            return trimmed;
        }
    }
}
