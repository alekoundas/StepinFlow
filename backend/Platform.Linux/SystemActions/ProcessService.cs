using Core.Helpers;
using Core.Ports;
using System.Diagnostics;

namespace Platform.Linux.SystemActions
{
    /// <summary>
    /// Starts and ends programs. What StepinFlow starts outlives it, as on Windows.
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

        public string? FindProgram(string program)
        {
            return ProgramFinder.Find(program);
        }

        public string? FindLauncher(int processId)
        {
            return LauncherFinder.Find(_processes, processId);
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

                string? file = ProgramFinder.Find(named);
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

        private string? Open(string link)
        {
            if (ProgramFinder.Find(_opener) == null)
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
