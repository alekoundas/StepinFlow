using Core.Helpers;
using System.Globalization;
using System.Text;

namespace Platform.Linux.SystemActions
{
    /// <summary>
    /// The processes running, where the kernel lists them: a folder each under /proc, named by its
    /// id. A process is named by its program, without .exe or .x86_64.
    /// </summary>
    public sealed class ProcessTable
    {
        private const int CUT_BYTES = 15; // The kernel keeps no more of a program's name: Firestone.x86_6.
        private const byte EXITED = (byte)'Z'; // Its parent has not noticed yet, so it is still listed.

        private readonly string _folder;

        public ProcessTable() : this("/proc")
        {
        }

        /// <summary>For a test, which brings a folder of its own.</summary>
        public ProcessTable(string folder)
        {
            _folder = folder;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Empty when it is not running.</summary>
        public string NameOf(int processId)
        {
            string folder = Path.Combine(_folder, processId.ToString(CultureInfo.InvariantCulture));

            try
            {
                // "4242 (Firestone.x86_6) S 1 ...": a name may hold spaces and brackets of its own.
                byte[] stat = File.ReadAllBytes(Path.Combine(folder, "stat"));
                int open = Array.IndexOf(stat, (byte)'(');
                int close = Array.LastIndexOf(stat, (byte)')');
                if (open < 0 || close < open || close + 2 >= stat.Length || stat[close + 2] == EXITED)
                    return string.Empty;

                byte[] name = stat[(open + 1)..close];
                if (name.Length >= CUT_BYTES)
                    name = WholeName(name, File.ReadAllBytes(Path.Combine(folder, "cmdline")));

                return ProcessNameHelper.WithoutEnding(Encoding.UTF8.GetString(name));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return string.Empty;
            }
        }

        /// <summary>Every process of the program, named with or without its ending. None for a blank name.</summary>
        public List<int> IdsOf(string name)
        {
            List<int> processIds = new List<int>();

            string program = ProcessNameHelper.WithoutEnding(name);
            if (program.Length == 0)
                return processIds;

            foreach (string folder in Directory.EnumerateDirectories(_folder))
            {
                if (!int.TryParse(Path.GetFileName(folder), NumberStyles.None, CultureInfo.InvariantCulture, out int processId))
                    continue;

                if (string.Equals(NameOf(processId), program, StringComparison.OrdinalIgnoreCase))
                    processIds.Add(processId);
            }

            return processIds;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The command line's first argument whose file the cut name begins: the program itself, or
        // the script an interpreter executes. A Windows program under Wine has its path with
        // backslashes.
        private static byte[] WholeName(byte[] cut, byte[] commandLine)
        {
            int start = 0;

            while (start < commandLine.Length)
            {
                int end = Array.IndexOf(commandLine, (byte)0, start);
                if (end < 0)
                    end = commandLine.Length;

                ReadOnlySpan<byte> argument = commandLine.AsSpan(start, end - start);
                ReadOnlySpan<byte> file = argument[(argument.LastIndexOfAny((byte)'/', (byte)'\\') + 1)..];
                if (file.StartsWith(cut))
                    return file.ToArray();

                start = end + 1;
            }

            return cut;
        }
    }
}
