namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>
    /// Stands where pkexec stands, so nothing asks for a password and nothing becomes root. It does with its
    /// arguments what the test's script says. Its folder is all that is on the PATH then.
    /// </summary>
    public sealed class FakePkexec : IDisposable
    {
        public FakePkexec(TestEnvironment environment, string script)
        {
            AddProgram("pkexec", script);
            environment.Set("PATH", Folder);
        }

        public string Folder { get; } = Directory.CreateTempSubdirectory("sflw-pkexec-").FullName;

        /// <summary>Another program on the PATH.</summary>
        public void AddProgram(string name, string script)
        {
            // Executable, as a copy of sh is.
            string path = Path.Combine(Folder, name);
            File.Copy("/bin/sh", path);
            File.WriteAllText(path, "#!/bin/sh\n" + script.ReplaceLineEndings("\n"));
        }

        public void Dispose()
        {
            Directory.Delete(Folder, recursive: true);
        }
    }
}
