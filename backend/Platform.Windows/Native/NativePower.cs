using System.Runtime.InteropServices;

namespace Platform.Windows.Native
{
    /// <summary>
    /// Locking the PC and putting it to sleep. The reason for a refusal is the last Win32 error.
    /// </summary>
    internal static partial class NativePower
    {
        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool LockWorkStation();

        [LibraryImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetSuspendState(
            [MarshalAs(UnmanagedType.Bool)] bool hibernate,
            [MarshalAs(UnmanagedType.Bool)] bool forceCritical,
            [MarshalAs(UnmanagedType.Bool)] bool disableWakeEvent);
    }
}
