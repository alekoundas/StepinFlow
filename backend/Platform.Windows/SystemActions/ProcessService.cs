using System.Diagnostics;

using Core.Helpers;
using Core.Ports;
using Microsoft.Win32;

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

        private const string APP_PATHS = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\";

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
            Process[] processes = ProcessesOf(name);

            foreach (Process process in processes)
                process.Dispose();

            return processes.Length > 0;
        }

        // As taskkill /F did: every process of the name, and none of what they started.
        public string? KillAll(string name)
        {
            Process[] processes = ProcessesOf(name);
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

        // A program's own path starts it again on Windows.
        public string? FindLauncher(int processId)
        {
            return null;
        }

        // Another process's environment cannot be read on Windows. A game's program names it instead.
        public string? FindSteamGame(int processId)
        {
            return null;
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

        // As the shell looks: the path itself, else each folder on the PATH with each of PATHEXT's
        // endings, else App Paths, where an installer registers a program it leaves off the PATH.
        public string? FindProgram(string program)
        {
            if (Path.IsPathRooted(program))
            {
                if (File.Exists(program) || Directory.Exists(program))
                    return program;

                return null;
            }

            string[] endings = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string[] folders = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            List<string> names = [program, .. endings.Select(x => program + x)];

            foreach (string folder in folders)
            {
                foreach (string name in names)
                {
                    string candidate = Path.Combine(folder.Trim('"'), name);
                    if (File.Exists(candidate))
                        return candidate;
                }
            }

            return FromAppPaths(program);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // .NET takes a blank name for every process there is, and a variable can come out blank.
        private static Process[] ProcessesOf(string name)
        {
            string program = ProcessNameHelper.WithoutEnding(name);
            if (program.Length == 0)
                return [];

            return Process.GetProcessesByName(program);
        }

        // The person's own entries, then the machine's in both views, as a 32 bit installer writes
        // to its own.
        private static string? FromAppPaths(string program)
        {
            string name = program;
            if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                name += ".exe";

            using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using RegistryKey machine32 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            RegistryKey[] roots = [Registry.CurrentUser, machine, machine32];

            foreach (RegistryKey root in roots)
            {
                using RegistryKey? key = root.OpenSubKey(APP_PATHS + name);
                if (key?.GetValue(null) is not string registered)
                    continue;

                string path = Environment.ExpandEnvironmentVariables(registered).Trim().Trim('"');
                if (File.Exists(path))
                    return path;
            }

            return null;
        }
    }
}
