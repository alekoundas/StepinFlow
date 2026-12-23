namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)
    public interface IProcessService
    {
        /// <summary>
        /// Force closes one process, and everything it started: the one a window belongs to. Never
        /// throws. False means it is still running, or that it holds the windows of other programs
        /// too, the way the desktop's shell does, and was left alone.
        /// </summary>
        bool Kill(int processId);

        /// <summary>
        /// Whether a process of the program is running, named with or without its ending: .exe on
        /// Windows, .x86_64 on Linux.
        /// </summary>
        bool IsRunning(string name);

        /// <summary>
        /// Force closes every process of the program, named as for <see cref="IsRunning"/>. Never
        /// throws: null when none is left running, else why not.
        /// </summary>
        string? KillAll(string name);

        /// <summary>
        /// The file Launch would start for the program: the one its path names, or the first of the
        /// name on the PATH, and on Windows an App Paths entry too. Null when this machine has none.
        /// </summary>
        string? FindProgram(string program);

        /// <summary>
        /// What starts the process's app again: its program's file, or on Linux its Steam game's link or
        /// its package's launcher, where it has one. Null when it has exited, or will not say, which is
        /// usually an elevated process refusing a caller that is not.
        /// </summary>
        string? FindLauncher(int processId);

        /// <summary>
        /// Starts a program, a document or a URL the way the desktop opens one, and returns at once
        /// rather than waiting for it to close. Never throws: null when it started, else why not.
        /// </summary>
        string? Launch(string program, string arguments, string workingDirectory);
    }
}
