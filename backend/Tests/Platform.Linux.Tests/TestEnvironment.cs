using Platform.Linux.Tests.Native;

namespace Platform.Linux.Tests
{
    /// <summary>
    /// What a test puts into the environment, taken out again after it. Every test reads the same one, so
    /// only those of <see cref="NonParallelCollection"/> may.
    /// </summary>
    public sealed class TestEnvironment : IDisposable
    {
        private readonly Dictionary<string, string?> _before = new Dictionary<string, string?>();

        public void Set(string name, string? value)
        {
            _before.TryAdd(name, Environment.GetEnvironmentVariable(name));
            Put(name, value);
        }

        /// <summary>The desktop StepinFlow finds itself on, as the session names both.</summary>
        public void SetDesktop(string sessionType, string desktop)
        {
            Set("XDG_SESSION_TYPE", sessionType);
            Set("XDG_CURRENT_DESKTOP", desktop);
        }

        public void Dispose()
        {
            foreach (KeyValuePair<string, string?> variable in _before)
                Put(variable.Key, variable.Value);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // .NET changes a copy of its own, which a C library such as Wayland's does not read.
        private static void Put(string name, string? value)
        {
            Environment.SetEnvironmentVariable(name, value);
            if (OperatingSystem.IsLinux())
                NativeEnvironment.Set(name, value);
        }
    }
}
