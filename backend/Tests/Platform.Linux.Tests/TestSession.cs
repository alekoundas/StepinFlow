using Platform.Linux.Tests;

[assembly: AssemblyFixture(typeof(TestSession))]

namespace Platform.Linux.Tests
{
    /// <summary>
    /// The desktop session that StepinFlow's own constructors find in every test: buses nothing listens on,
    /// and folders of the tests' own. The person's, which they would find otherwise, is never asked or changed.
    /// </summary>
    public sealed class TestSession : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-session-").FullName;

        public TestSession()
        {
            Environment.SetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS", $"unix:path={_folder}/session-bus");
            Environment.SetEnvironmentVariable("DBUS_SYSTEM_BUS_ADDRESS", $"unix:path={_folder}/system-bus");
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(_folder, "data"));
            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(_folder, "config"));
        }

        public void Dispose()
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
