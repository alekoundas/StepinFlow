using Core.Ports;

namespace Platform.Linux.SystemActions
{
    /// <summary>
    /// Stands in until phase 16.1, apart from finding a program: knows no process's path, sees no
    /// program running, and refuses to start or end one.
    /// </summary>
    public sealed class ProcessService : IProcessService
    {
        private const string NOT_ON_LINUX_YET = "Starting and ending programs is not available on Linux yet.";

        public bool Kill(int processId)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public bool IsRunning(string name)
        {
            return false;
        }

        public string? KillAll(string name)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public string? GetExecutablePath(int processId)
        {
            return null;
        }

        // As exec looks: a path as it is, and a name in each folder on the PATH.
        public string? FindProgram(string program)
        {
            if (program.Contains('/', StringComparison.Ordinal))
            {
                if (File.Exists(program) || Directory.Exists(program))
                    return program;

                return null;
            }

            string[] folders = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(':', StringSplitOptions.RemoveEmptyEntries);

            foreach (string folder in folders)
            {
                string candidate = Path.Combine(folder, program);
                if (File.Exists(candidate))
                    return candidate;
            }

            return null;
        }

        public string? Launch(string program, string arguments, string workingDirectory)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }
    }
}
