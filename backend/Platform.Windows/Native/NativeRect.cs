using System.Runtime.InteropServices;

namespace Platform.Windows.Native
{
    /// <summary>Win32's RECT.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
