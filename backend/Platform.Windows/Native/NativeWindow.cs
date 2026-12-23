using System.Drawing;
using System.Runtime.InteropServices;

namespace Platform.Windows.Native
{
    /// <summary>
    /// Any program's windows by their handles, in physical pixels.
    /// </summary>
    internal static partial class NativeWindow
    {
        //==================================================
        // P/Invoke Ask a window to close
        //==================================================
        [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        private const uint WM_CLOSE = 0x0010;


        //==================================================
        // P/Invoke See if window is visible
        //==================================================
        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool IsWindowVisible(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool IsWindow(IntPtr hWnd);


        //==================================================
        // P/Invoke Get all app windows
        //==================================================
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);


        //==================================================
        // P/Invoke Get the window the user is actually in
        //==================================================
        [LibraryImport("user32.dll")]
        public static partial IntPtr GetForegroundWindow();

        private const int SW_RESTORE = 9;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetForegroundWindow(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool IsIconic(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);


        //==================================================
        // P/Invoke The window under a point
        //==================================================
        [LibraryImport("user32.dll")]
        private static partial IntPtr WindowFromPoint(NativePoint point);

        [LibraryImport("user32.dll")]
        private static partial IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);
        private const uint GA_ROOT = 2;


        //==================================================
        // P/Invoke Get window name (max 512 chars)
        //==================================================
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, [Out] char[] lpString, int nMaxCount);

        // Reuse buffer to reduce allocations. ThreadStatic because the IPC pipe runs handlers on the
        // thread pool: a shared buffer lets two concurrent lookups read each other's titles.
        [ThreadStatic]
        private static char[]? _titleBuffer;


        //==================================================
        // P/Invoke Get window size (RECT)
        //==================================================
        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetWindowRect(IntPtr hWnd, out NativeRect lpRect);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetClientRect(IntPtr hWnd, out NativeRect lpRect);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool ClientToScreen(IntPtr hWnd, ref NativePoint lpPoint);

        [LibraryImport("user32.dll")]
        private static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);




        //==================================================
        // Public methods
        //==================================================

        /// <summary>Every top-level window, hidden ones too, front first.</summary>
        public static List<IntPtr> GetTopLevelWindows()
        {
            List<IntPtr> windows = new List<IntPtr>();

            EnumWindows((hWnd, lParam) =>
            {
                windows.Add(hWnd);
                return true;

            }, IntPtr.Zero);

            return windows;
        }

        // A point lands on the deepest control under it. The window a person sees is its root.
        public static IntPtr GetWindowAt(Point point)
        {
            IntPtr hWnd = WindowFromPoint(new NativePoint { X = point.X, Y = point.Y });

            return GetAncestor(hWnd, GA_ROOT);
        }

        public static string GetTitle(IntPtr hWnd)
        {
            _titleBuffer ??= new char[512];

            int length = GetWindowText(hWnd, _titleBuffer, _titleBuffer.Length);
            return new string(_titleBuffer, 0, length);
        }

        /// <summary>0 when it is not a live window.</summary>
        public static int GetProcessId(IntPtr hWnd)
        {
            _ = GetWindowThreadProcessId(hWnd, out uint processId);
            return (int)processId;
        }

        /// <summary>The whole window, title bar and borders included. Empty when it is not a live one.</summary>
        public static Rectangle GetBounds(IntPtr hWnd)
        {
            if (!GetWindowRect(hWnd, out NativeRect rect))
                return Rectangle.Empty;

            return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        }

        /// <summary>Its inside, where that is on screen. Empty when it is not a live window.</summary>
        public static Rectangle GetClientBounds(IntPtr hWnd)
        {
            if (!GetClientRect(hWnd, out NativeRect rect))
                return Rectangle.Empty;

            NativePoint origin = new NativePoint { X = rect.Left, Y = rect.Top };
            if (!ClientToScreen(hWnd, ref origin))
                return Rectangle.Empty;

            return new Rectangle(origin.X, origin.Y, rect.Right - rect.Left, rect.Bottom - rect.Top);
        }

        public static void Restore(IntPtr hWnd)
        {
            ShowWindow(hWnd, SW_RESTORE);
        }

        public static bool Resize(IntPtr hWnd, int width, int height)
        {
            return SetWindowPos(hWnd, IntPtr.Zero, 0, 0, width, height, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
        }

        public static bool Move(IntPtr hWnd, int x, int y)
        {
            return SetWindowPos(hWnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }

        public static bool PostClose(IntPtr hWnd)
        {
            return PostMessage(hWnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
