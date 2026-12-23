using System.Runtime.InteropServices;

namespace Platform.Windows.Native
{
    /// <summary>Win32's POINT. LibraryImport does not take .NET's own Point.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct NativePoint
    {
        public int X;
        public int Y;
    }
}
