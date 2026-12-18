using Core.Ports;

namespace Transport.Tests.Fakes
{
    /// <summary>A machine with every program, for validation. Nothing here starts or ends one.</summary>
    public sealed class FakeProcessService : IProcessService
    {
        public string? FindProgram(string program)
        {
            return program;
        }

        public bool Kill(int processId)
        {
            throw new NotImplementedException();
        }

        public bool IsRunning(string name)
        {
            throw new NotImplementedException();
        }

        public string? KillAll(string name)
        {
            throw new NotImplementedException();
        }

        public string? GetExecutablePath(int processId)
        {
            throw new NotImplementedException();
        }

        public string? FindLauncher(int processId)
        {
            throw new NotImplementedException();
        }

        public string? FindSteamGame(int processId)
        {
            throw new NotImplementedException();
        }

        public string? Launch(string program, string arguments, string workingDirectory)
        {
            throw new NotImplementedException();
        }
    }
}
