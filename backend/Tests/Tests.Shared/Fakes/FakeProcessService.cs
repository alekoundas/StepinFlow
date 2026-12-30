using Core.Helpers;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>Starts and ends nothing: keeps what it was asked, and does what a test says a program would.</summary>
    public sealed class FakeProcessService : IProcessService
    {
        /// <summary>The processes running, by id: what starts each one's app, which it is named after.</summary>
        public Dictionary<int, string> Running { get; } = new Dictionary<int, string>();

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
            Running.Remove(processId);
            OnKill?.Invoke();
            return true;
        }

        public List<string> KilledByName { get; } = new List<string>();

        /// <summary>Why ending a program by name fails. Null when it works.</summary>
        public string? KillAllError { get; set; }

        public bool IsRunning(string name)
        {
            return IdsOf(name).Count > 0;
        }

        public string? KillAll(string name)
        {
            if (KillAllError != null)
                return KillAllError;

            KilledByName.Add(name);
            foreach (int processId in IdsOf(name))
                Running.Remove(processId);

            return null;
        }

        public string? FindLauncher(int processId)
        {
            return Running.GetValueOrDefault(processId);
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
            if (MissingPrograms.Contains(program))
                return "there is no such program or file on this PC.";

            Launched.Add($"{program} | {arguments}");
            OnLaunch?.Invoke();
            return null;
        }

        private List<int> IdsOf(string name)
        {
            string program = ProcessNameHelper.WithoutEnding(name);
            if (program.Length == 0)
                return [];

            return Running.Where(x => string.Equals(NameOf(x.Value), program, StringComparison.OrdinalIgnoreCase)).Select(x => x.Key).ToList();
        }

        // The end of its path, as either system writes one.
        private static string NameOf(string program)
        {
            return ProcessNameHelper.WithoutEnding(program.Split('\\', '/')[^1]);
        }
    }
}
