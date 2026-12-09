using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

using Core.Models.Business;
using Core.Ports;

namespace Platform.Windows.Shell
{
    /// <summary>
    /// PowerShell 5.1, which every Windows has. It and every program it starts write in the
    /// console's code page, the system's OEM one, so that is what the output is read in.
    /// </summary>
    public sealed partial class ShellService : IShellService
    {
        // -Command exits 0 or 1 whatever its last program returned, where cmd kept the program's code.
        private const string KEEP_EXIT_CODE = "\nif (-not $?) { if ($LASTEXITCODE) { exit $LASTEXITCODE } exit 1 }";

        [LibraryImport("kernel32.dll")]
        private static partial uint GetOEMCP();


        public async Task<ShellOutput> ExecuteAsync(string command, string workingDirectory, CancellationToken ct)
        {
            Encoding encoding = ConsoleEncoding();

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = encoding,
                StandardErrorEncoding = encoding,
            };

            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-NonInteractive");
            startInfo.ArgumentList.Add("-Command");
            startInfo.ArgumentList.Add(command + KEEP_EXIT_CODE);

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
                // The tree: what PowerShell started outlives it.
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                throw;
            }

            return new ShellOutput(process.ExitCode, (await standardOutput).TrimEnd('\r', '\n'), (await standardError).TrimEnd('\r', '\n'));
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The system's, which a new console starts with, and not the user's culture's: Greek on an
        // English Windows writes 437, not 737. .NET carries only UTF and Latin-1 without the provider.
        private static Encoding ConsoleEncoding()
        {
            int codePage = (int)GetOEMCP();

            Encoding? encoding = CodePagesEncodingProvider.Instance.GetEncoding(codePage);
            if (encoding != null)
                return encoding;

            return Encoding.GetEncoding(codePage);
        }
    }
}
