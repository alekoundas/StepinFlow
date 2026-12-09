namespace Core.Models.Business
{
    /// <summary>What a command left once it exited.</summary>
    public sealed class ShellOutput
    {
        public ShellOutput(int exitCode, string standardOutput, string standardError)
        {
            ExitCode = exitCode;
            StandardOutput = standardOutput;
            StandardError = standardError;
        }

        public int ExitCode { get; }
        public string StandardOutput { get; }
        public string StandardError { get; }
    }
}
