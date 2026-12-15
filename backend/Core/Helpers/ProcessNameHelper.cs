namespace Core.Helpers
{
    /// <summary>
    /// A process's name without the ending its program has on one system only, so a flow made on
    /// Windows finds the same program on Linux: Firestone.exe here is Firestone.x86_64 there.
    /// </summary>
    public static class ProcessNameHelper
    {
        private static readonly string[] ENDINGS = [".exe", ".x86_64"];

        public static string WithoutEnding(string name)
        {
            string program = name.Trim();

            foreach (string ending in ENDINGS)
            {
                if (program.EndsWith(ending, StringComparison.OrdinalIgnoreCase))
                    program = program[..^ending.Length];
            }

            return program;
        }
    }
}
