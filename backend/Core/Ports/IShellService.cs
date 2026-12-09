using Core.Models.Business;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)
    public interface IShellService
    {
        /// <summary>
        /// Executes one line in the system's shell, PowerShell on Windows and bash on Linux, and
        /// waits for it to exit. Cancelling ends it and everything it started, then throws.
        /// </summary>
        Task<ShellOutput> ExecuteAsync(string command, string workingDirectory, CancellationToken ct);
    }
}
