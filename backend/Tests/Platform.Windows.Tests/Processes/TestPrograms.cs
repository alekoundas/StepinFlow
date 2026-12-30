using System.Diagnostics;
using Platform.Windows.Tests.Native;

namespace Platform.Windows.Tests.Processes
{
    /// <summary>
    /// Programs of the test's own, none with a window: Windows' sort, which waits for its input until it is
    /// ended, copied under the name a test gives it.
    /// </summary>
    internal sealed class TestPrograms : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-programs-").FullName;
        private readonly List<Process> _started = new List<Process>();

        /// <summary>Ends what still runs. What one of them started ends with its input.</summary>
        public void Dispose()
        {
            foreach (Process process in _started)
            {
                process.StandardInput.Close();
                if (!process.HasExited)
                    process.Kill();

                process.WaitForExit();
                process.Dispose();
            }

            SpinWait.SpinUntil(IsFolderGone, TimeSpan.FromSeconds(10)).ShouldBeTrue();
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Puts one of this name on the PC, and gives its path.</summary>
        public string Install(string name)
        {
            return Copy("sort.exe", name);
        }

        /// <summary>Starts it, and returns once it reads its input: one ended as it starts takes what it started with it.</summary>
        public int Start(string program, params string[] arguments)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo(program, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
            };

            Process process = Process.Start(startInfo)!;
            _started.Add(process);

            // On a pipe, the second flush returns once the line has been read.
            process.StandardInput.WriteLine("a line to sort");
            process.StandardInput.Flush();
            ((FileStream)process.StandardInput.BaseStream).Flush(flushToDisk: true);

            return process.Id;
        }

        /// <summary>Starts one of this name which has started the other, and waits for it.</summary>
        public int StartParentOf(string program, string name)
        {
            return Start(Copy("cmd.exe", name), "/d", "/c", program);
        }

        /// <summary>Has it refuse to be ended by anyone else.</summary>
        public void RefuseToEnd(int processId)
        {
            NativeProcess.RefuseToEnd(_started.Single(x => x.Id == processId).SafeHandle);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private string Copy(string windowsProgram, string name)
        {
            string program = Path.Combine(_folder, name + ".exe");
            File.Copy(Path.Combine(Environment.SystemDirectory, windowsProgram), program);
            return program;
        }

        // A program's file is held for a moment after it has ended.
        private bool IsFolderGone()
        {
            try
            {
                Directory.Delete(_folder, recursive: true);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
