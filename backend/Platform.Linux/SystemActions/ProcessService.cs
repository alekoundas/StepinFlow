using Core.Helpers;
using Core.Ports;
using System.Diagnostics;

namespace Platform.Linux.SystemActions
{
    /// <summary>
    /// Finds, starts and ends programs. What StepinFlow starts outlives it, as on Windows.
    /// </summary>
    public sealed class ProcessService : IProcessService
    {
        // The desktop itself, which has windows of its own among the programs' ones.
        private static readonly string[] DESKTOP_PROGRAMS = ["plasmashell", "kwin_wayland", "gnome-shell"];

        // Gives a link, a document or a folder to the program the desktop opens it with.
        private const string OPENER = "xdg-open";

        // A session of its own, so that neither StepinFlow's end nor its terminal's is the program's,
        // and none of StepinFlow's input and output.
        private const string START_DETACHED = "exec setsid \"$0\" \"$@\" < /dev/null > /dev/null 2>&1";

        // setsid's, for a program that did not start.
        private const int NOT_EXECUTABLE = 126;
        private const int NOT_FOUND = 127;

        // A program that will not start says so at once; the opener says so once the desktop has looked.
        private const int PROGRAM_FAILS_WITHIN_MS = 300;
        private const int OPENER_FAILS_WITHIN_MS = 3_000;

        private const UnixFileMode MAY_EXECUTE = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

        // What the kernel puts after a program's path once an update has replaced the file.
        private const string REPLACED = " (deleted)";

        // Steam's, in the environment of each game it starts.
        private const string STEAM_GAME = "SteamAppId";

        // An AppImage's file and the folder it runs its program from, in that program's environment.
        private const string APP_IMAGE = "APPIMAGE";
        private const string APP_IMAGE_FOLDER = "APPDIR";

        // Where Snap mounts each snap, Ubuntu's and then Fedora's, each with its launchers in bin.
        private static readonly string[] SNAP_FOLDERS = ["/snap", "/var/lib/snapd/snap"];

        private readonly ProcessTable _processes;
        private readonly string _opener;

        public ProcessService(ProcessTable processes) : this(processes, OPENER)
        {
        }

        /// <summary>For a test, which brings an opener of its own.</summary>
        public ProcessService(ProcessTable processes, string opener)
        {
            _processes = processes;
            _opener = opener;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public bool Kill(int processId)
        {
            if (DESKTOP_PROGRAMS.Contains(_processes.NameOf(processId)))
                return false;

            try
            {
                using Process process = Process.GetProcessById(processId);
                process.Kill(entireProcessTree: true);
                return true;
            }
            catch (ArgumentException)
            {
                // Not running, so already gone.
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool IsRunning(string name)
        {
            return _processes.IdsOf(name).Count > 0;
        }

        public string? KillAll(string name)
        {
            List<int> processIds = _processes.IdsOf(name);
            int refused = 0;
            string reason = string.Empty;

            foreach (int processId in processIds)
            {
                try
                {
                    using Process process = Process.GetProcessById(processId);
                    process.Kill();
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
                {
                    // Exited already.
                }
                catch (Exception ex)
                {
                    refused++;
                    reason = ex.Message;
                }
            }

            if (refused == 0)
                return null;

            return $"{refused} of the {processIds.Count} processes named {name} would not end: {reason}";
        }

        public string? GetExecutablePath(int processId)
        {
            string? program = new FileInfo($"/proc/{processId}/exe").LinkTarget;
            if (program == null)
                return null;

            if (program.EndsWith(REPLACED, StringComparison.Ordinal))
                program = program[..^REPLACED.Length];

            // A Flatpak's is the path inside its sandbox, where nothing outside can start it.
            if (!File.Exists(program))
                return null;

            return program;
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

        // An AppImage's program runs from a folder that goes when it quits, a Snap's from one named by
        // its revision, and a Flatpak's path is the one inside its sandbox.
        public string? FindLauncher(int processId)
        {
            string? program;
            try
            {
                program = new FileInfo($"/proc/{processId}/exe").LinkTarget;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Exited, or another user's.
                return null;
            }

            if (program == null)
                return null;

            // What an AppImage's program starts gets both as well, from a folder not the AppImage's.
            string[] environment = EnvironmentOf(processId);
            string? appImage = ValueOf(environment, APP_IMAGE);
            string? appImageFolder = ValueOf(environment, APP_IMAGE_FOLDER);
            if (appImage != null && appImageFolder != null && program.StartsWith(appImageFolder.TrimEnd('/') + "/", StringComparison.Ordinal))
            {
                if (File.Exists(appImage))
                    return appImage;

                return null;
            }

            string? unit = UnitOf(processId);
            if (unit == null)
                return null;

            string? snapCommand = AppScope.SnapCommandOf(unit);
            if (snapCommand != null)
                return SnapLauncherOf(snapCommand, program);

            string? flatpak = AppScope.FlatpakIdOf(unit);
            if (flatpak != null)
                return FlatpakLauncherOf(flatpak);

            return null;
        }

        public string? FindSteamGame(int processId)
        {
            string? game = ValueOf(EnvironmentOf(processId), STEAM_GAME);
            if (game == null || game.Length == 0 || game == "0" || !game.All(char.IsAsciiDigit))
                return null;

            return game;
        }

        public string? Launch(string program, string arguments, string workingDirectory)
        {
            try
            {
                if (CommandLineHelper.IsLink(program))
                    return Open(program);

                // A relative path is from the folder it starts in.
                string named = program;
                if (program.Contains('/', StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(workingDirectory))
                    named = Path.GetFullPath(program, Path.GetFullPath(workingDirectory));

                string? file = FindProgram(named);
                if (file == null)
                    return "there is no such program or file on this PC.";

                if (Directory.Exists(file) || !IsProgram(file))
                    return Open(file);

                if ((new FileInfo(file).UnixFileMode & MAY_EXECUTE) == 0)
                    return "its file is not allowed to execute. Allow it in the file's properties, or with chmod +x.";

                int? exitCode = Start(file, arguments, workingDirectory, PROGRAM_FAILS_WITHIN_MS);
                if (exitCode == NOT_EXECUTABLE || exitCode == NOT_FOUND)
                    return "its file is there but this PC could not execute it. Something it needs may be missing, or it is made for another kind of PC.";

                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The unit of the systemd scope the process runs in, which Snap and Flatpak start each app in.
        private static string? UnitOf(int processId)
        {
            try
            {
                return AppScope.UnitOf(File.ReadAllText($"/proc/{processId}/cgroup"));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        // A classic snap's scope also holds the system's programs it starts, which its launcher does not.
        private static string? SnapLauncherOf(string command, string program)
        {
            // The command is the snap's name, or the snap's and its app's with a dot between.
            string snap = command.Split('.')[0];
            if (!SNAP_FOLDERS.Any(x => program.StartsWith($"{x}/{snap}/", StringComparison.Ordinal)))
                return null;

            foreach (string folder in SNAP_FOLDERS)
            {
                string launcher = $"{folder}/bin/{command}";
                if (File.Exists(launcher))
                    return launcher;
            }

            return null;
        }

        // The person's own installation's, else the system's.
        private static string? FlatpakLauncherOf(string id)
        {
            string dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? string.Empty;
            if (dataHome.Length == 0)
                dataHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");

            string[] installations = [Path.Combine(dataHome, "flatpak"), "/var/lib/flatpak"];
            foreach (string installation in installations)
            {
                string launcher = Path.Combine(installation, "exports", "bin", id);
                if (File.Exists(launcher))
                    return launcher;
            }

            return null;
        }

        // NAME=value each, as the process was started. None once it exited, and for another user's.
        private static string[] EnvironmentOf(int processId)
        {
            try
            {
                return File.ReadAllText($"/proc/{processId}/environ").Split('\0', StringSplitOptions.RemoveEmptyEntries);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return [];
            }
        }

        private static string? ValueOf(string[] environment, string name)
        {
            foreach (string variable in environment)
            {
                if (variable.Length > name.Length && variable[name.Length] == '=' && variable.StartsWith(name, StringComparison.Ordinal))
                    return variable[(name.Length + 1)..];
            }

            return null;
        }

        private string? Open(string link)
        {
            if (FindProgram(_opener) == null)
                return $"{_opener}, which opens links and documents, is not installed.";

            int? exitCode = Start(_opener, Quoted(link), string.Empty, OPENER_FAILS_WITHIN_MS);
            if (exitCode != null && exitCode != 0)
                return "no program on this PC opens it.";

            return null;
        }

        // Its exit code when it was over within the time, else null.
        private static int? Start(string program, string arguments, string workingDirectory, int milliseconds)
        {
            // .NET splits the arguments, by the same rules on every system.
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "/bin/sh",
                Arguments = $"-c {Quoted(START_DETACHED)} {Quoted(program)} {arguments}",
            };

            if (!string.IsNullOrWhiteSpace(workingDirectory))
                startInfo.WorkingDirectory = workingDirectory;

            using Process? process = Process.Start(startInfo);
            if (process == null || !process.WaitForExit(milliseconds))
                return null;

            return process.ExitCode;
        }

        private static string Quoted(string argument)
        {
            return $"\"{argument.Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
        }

        // By how it begins, as the kernel looks: on a drive of Windows' every file may execute.
        private static bool IsProgram(string file)
        {
            try
            {
                using FileStream stream = File.OpenRead(file);
                byte[] start = new byte[4];
                int length = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
                ReadOnlySpan<byte> begins = start.AsSpan(0, length);

                return begins.StartsWith("\u007fELF"u8) || begins.StartsWith("#!"u8);
            }
            catch (UnauthorizedAccessException)
            {
                // A file that may only be executed, as sudo's can be.
                return true;
            }
        }
    }
}
