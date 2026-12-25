using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>Starts and ends nothing: keeps what it was asked, and does what a test says a program would.</summary>
    public sealed class FakeProcessService : IProcessService
    {
        /// <summary>What starts each running process's app, by its id. Any other has exited or will not say.</summary>
        public Dictionary<int, string> Launchers { get; } = new Dictionary<int, string>();

        /// <summary>Each process ended by its id.</summary>
        public List<int> Killed { get; } = new List<int>();

        /// <summary>False is a process that does not end when asked by its id.</summary>
        public bool Ends { get; set; } = true;

        /// <summary>What ending a process does, such as close its window.</summary>
        public Action? OnKill { get; set; }

        public bool Kill(int processId)
        {
            if (!Ends)
                return false;

            Killed.Add(processId);
            OnKill?.Invoke();
            return true;
        }

        /// <summary>The programs running, by name.</summary>
        public HashSet<string> Running { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public List<string> KilledByName { get; } = new List<string>();

        /// <summary>Why ending a program by name fails. Null when it works.</summary>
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

        public string? FindLauncher(int processId)
        {
            return Launchers.GetValueOrDefault(processId);
        }

        /// <summary>The programs this machine lacks. Any other is where it was asked for.</summary>
        public HashSet<string> MissingPrograms { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public List<string> LookedFor { get; } = new List<string>();

        public string? FindProgram(string program)
        {
            LookedFor.Add(program);

            if (MissingPrograms.Contains(program))
                return null;

            return program;
        }

        /// <summary>Each launch, as "program | arguments".</summary>
        public List<string> Launched { get; } = new List<string>();

        /// <summary>Why a launch fails. Null when it works.</summary>
        public string? LaunchError { get; set; }

        /// <summary>What a program does once started, such as open its window.</summary>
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
