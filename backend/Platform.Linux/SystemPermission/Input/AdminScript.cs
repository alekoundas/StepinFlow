using System.ComponentModel;
using System.Diagnostics;

namespace Platform.Linux.SystemPermission.Input
{
    /// <summary>
    /// Executes a script that changes the udev rule, as root through pkexec, which asks for an admin
    /// password in the desktop's own dialog.
    /// </summary>
    public static class AdminScript
    {
        // pkexec's exit codes for a password dialog the person closed, and for a refused or missing one.
        private const int PKEXEC_DISMISSED = 126;
        private const int PKEXEC_NOT_AUTHORIZED = 127;

        /// <summary>Empty when it went through; otherwise why not, in a sentence for the person. The argument is the script's $1.</summary>
        public static async Task<string> ExecuteAsync(string script, string argument)
        {
            if (HasNoNewPrivileges())
            {
                Console.Error.WriteLine("[AdminScript] StepinFlow has no new privileges, so pkexec cannot become root.");
                return "The program that started StepinFlow keeps it from ever becoming admin, so no password dialog can show. Start StepinFlow from a terminal or the app menu instead, then try again.";
            }

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "pkexec",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };

            // sh, then the script, then $0 and $1 for it.
            startInfo.ArgumentList.Add("/bin/sh");
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(script);
            startInfo.ArgumentList.Add("sh");
            startInfo.ArgumentList.Add(argument);

            try
            {
                using Process process = new Process { StartInfo = startInfo };
                process.Start();

                // Read before waiting, or a full pipe stops the program.
                Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
                Task<string> standardError = process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();
                await standardOutput;
                string error = (await standardError).Trim();

                if (process.ExitCode == 0)
                    return string.Empty;

                Console.Error.WriteLine($"[AdminScript] pkexec exited with {process.ExitCode}: {error}");

                if (process.ExitCode == PKEXEC_DISMISSED)
                    return "The password dialog was closed, so nothing changed.";

                if (process.ExitCode == PKEXEC_NOT_AUTHORIZED)
                    return "The password was not accepted, or the desktop could not show its password dialog.";

                return "The rule could not be changed: " + error;
            }
            catch (Win32Exception ex)
            {
                Console.Error.WriteLine("[AdminScript] pkexec could not start: " + ex.Message);
                return "This system has no pkexec, which asks for the admin password. Install it, then try again.";
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Linux's no-new-privileges flag: no process can drop it, every child keeps it, and a setuid
        // program such as pkexec stays the person under it.
        private static bool HasNoNewPrivileges()
        {
            try
            {
                return File.ReadLines("/proc/self/status").Any(x => x.StartsWith("NoNewPrivs:", StringComparison.Ordinal) && x.EndsWith('1'));
            }
            catch (IOException)
            {
                return false;
            }
        }
    }
}
