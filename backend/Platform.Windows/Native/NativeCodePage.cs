using System.Runtime.InteropServices;

namespace Platform.Windows.Native
{
    /// <summary>
    /// The code page a new console starts with.
    /// </summary>
    internal static partial class NativeCodePage
    {
        [LibraryImport("kernel32.dll")]
        public static partial uint GetOEMCP();
    }
}
