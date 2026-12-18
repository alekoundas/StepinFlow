using Core.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The program files of running processes, by id. Anything else has exited or will not say.</summary>
    public sealed class FakeProcessService : IProcessService
    {
        public Dictionary<int, string> ExecutablePaths { get; } = new Dictionary<int, string>();

        // Each process ended by its id, whether it would end, and what ending it does - close its
        // window, say.
        public List<int> Killed { get; } = new List<int>();
        public bool Ends { get; set; } = true;
        public Action? OnKill { get; set; }

        public bool Kill(int processId)
        {
            if (!Ends)
                return false;

            Killed.Add(processId);
            OnKill?.Invoke();
            return true;
        }

        // The programs running by name, each ended by name, and why ending them fails when it should.
        public HashSet<string> Running { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public List<string> KilledByName { get; } = new List<string>();
        public string? KillAllError { get; set; }

        public bool IsRunning(string name)
        {
            return Running.Contains(name);
        }

        public string? KillAll(string name)
        {
            if (KillAllError != null)
                return KillAllError;

            KilledByName.Add(name);
            Running.Remove(name);
            return null;
        }

        public string? GetExecutablePath(int processId)
        {
            return ExecutablePaths.GetValueOrDefault(processId);
        }

        // The launcher and the Steam game of each process that has one.
        public Dictionary<int, string> Launchers { get; } = new Dictionary<int, string>();
        public Dictionary<int, string> SteamGames { get; } = new Dictionary<int, string>();

        public string? FindLauncher(int processId)
        {
            return Launchers.GetValueOrDefault(processId);
        }

        public string? FindSteamGame(int processId)
        {
            return SteamGames.GetValueOrDefault(processId);
        }

        // The programs this machine lacks, and each one looked for. Any other is where it was asked for.
        public HashSet<string> MissingPrograms { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public List<string> LookedFor { get; } = new List<string>();

        public string? FindProgram(string program)
        {
            LookedFor.Add(program);

            if (MissingPrograms.Contains(program))
                return null;

            return program;
        }

        // Each launch as "program | arguments", why the next one fails when it should, and what the
        // program does once started - open its window, say.
        public List<string> Launched { get; } = new List<string>();
        public string? LaunchError { get; set; }
        public Action? OnLaunch { get; set; }

        public string? Launch(string program, string arguments, string workingDirectory)
        {
            if (LaunchError != null)
                return LaunchError;

            Launched.Add($"{program} | {arguments}");
            OnLaunch?.Invoke();
            return null;
        }
    }
}
