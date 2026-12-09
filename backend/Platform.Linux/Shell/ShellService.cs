using System.Diagnostics;
using System.Text;

using Core.Models.Business;
using Core.Ports;

namespace Platform.Linux.Shell
{
    /// <summary>
    /// bash, as the person's own terminal has, read in UTF-8. Ubuntu's /bin/sh is dash, which
    /// refuses some of what bash takes, so sh only where there is no bash.
    /// </summary>
    public sealed class ShellService : IShellService
    {
        private readonly string _shellPath = FindShell();

        public async Task<ShellOutput> ExecuteAsync(string command, string workingDirectory, CancellationToken ct)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = _shellPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(command);

            if (!string.IsNullOrWhiteSpace(workingDirectory))
                startInfo.WorkingDirectory = workingDirectory;

            using Process process = new Process { StartInfo = startInfo };
            process.Start();

            // Read before waiting, or a full pipe stops the program.
            Task<string> standardOutput = process.StandardOutput.ReadToEndAsync(ct);
            Task<string> standardError = process.StandardError.ReadToEndAsync(ct);

            try
            {
                await process.WaitForExitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                // The tree: what the shell started outlives it.
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                throw;
            }

            return new ShellOutput(process.ExitCode, (await standardOutput).TrimEnd('\n'), (await standardError).TrimEnd('\n'));
        }


        // ================================================================
        // Private methods
        // ================================================================

        // NixOS has bash only on the PATH.
        private static string FindShell()
        {
            if (File.Exists("/bin/bash"))
                return "/bin/bash";

            string[] folders = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(':', StringSplitOptions.RemoveEmptyEntries);

            foreach (string folder in folders)
            {
                string bash = Path.Combine(folder, "bash");
                if (File.Exists(bash))
                    return bash;
            }

            return "/bin/sh";
        }
    }
}
