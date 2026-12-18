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
        /// The program file the process was started from. Null when it has exited, or will not
        /// say, which is usually an elevated process refusing a caller that is not.
        /// </summary>
        string? GetExecutablePath(int processId);

        /// <summary>
        /// The file Launch would start for the program: the one its path names, or the first of the
        /// name on the PATH, and on Windows an App Paths entry too. Null when this machine has none.
        /// </summary>
        string? FindProgram(string program);

        /// <summary>
        /// What starts the process's app again where its program's path would not: on Linux a Snap's
        /// or a Flatpak's launcher, or an AppImage's file. Null for any other program, and on Windows,
        /// where the program's path does.
        /// </summary>
        string? FindLauncher(int processId);

        /// <summary>The Steam game a process is, from what Steam gave it as it started it. Null when none, and on Windows.</summary>
        string? FindSteamGame(int processId);

        /// <summary>
        /// Starts a program, a document or a URL the way the desktop opens one, and returns at once
        /// rather than waiting for it to close. Never throws: null when it started, else why not.
        /// </summary>
        string? Launch(string program, string arguments, string workingDirectory);
    }
}
