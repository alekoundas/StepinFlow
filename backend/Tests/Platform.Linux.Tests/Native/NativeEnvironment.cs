using System.Runtime.InteropServices;

namespace Platform.Linux.Tests.Native
{
    /// <summary>The environment as a C library reads it.</summary>
    internal static class NativeEnvironment
    {
        [DllImport("libc", CharSet = CharSet.Ansi, BestFitMapping = false, ThrowOnUnmappableChar = true)]
        private static extern int setenv(string name, string value, int overwrite);

        [DllImport("libc", CharSet = CharSet.Ansi, BestFitMapping = false, ThrowOnUnmappableChar = true)]
        private static extern int unsetenv(string name);

        public static void Set(string name, string? value)
        {
            if (value == null)
                _ = unsetenv(name);
            else
                _ = setenv(name, value, 1);
        }
    }
}
