using Core.Models.Business;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>Answers each command with what the test set up, or never, until it is cancelled.</summary>
    public sealed class FakeShellService : IShellService
    {
        /// <summary>Each command, as "command | working directory".</summary>
        public List<string> Executed { get; } = new List<string>();
        public ShellOutput Answer { get; set; } = new ShellOutput(0, string.Empty, string.Empty);
        public bool NeverExits { get; set; }

        public async Task<ShellOutput> ExecuteAsync(string command, string workingDirectory, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Executed.Add($"{command} | {workingDirectory}");

            if (NeverExits)
                await Task.Delay(Timeout.Infinite, ct);

            return Answer;
        }
    }
}
