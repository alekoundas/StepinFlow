namespace Platform.Linux.SystemActions
{
    /// <summary>Where a program's file is, looked for as exec does.</summary>
    public static class ProgramFinder
    {
        /// <summary>A path as it is, and a name in each folder on the PATH. Null when nothing is there.</summary>
        public static string? Find(string program)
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
    }
}
