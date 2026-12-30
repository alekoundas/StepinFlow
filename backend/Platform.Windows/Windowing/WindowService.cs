using Core.Models.Business;
using Core.Ports;
using Platform.Windows.Native;
using System.Diagnostics;
using System.Drawing;

namespace Platform.Windows.Windowing
{
    internal sealed class WindowService : IWindowService
    {
        // ================================================================
        // Public methods
        // ================================================================

        public IReadOnlyList<SystemWindow> ListWindows()
        {
            List<SystemWindow> windows = new List<SystemWindow>();

            foreach (IntPtr hWnd in NativeWindow.GetTopLevelWindows())
            {
                if (!NativeWindow.IsWindowVisible(hWnd))
                    continue;

                string title = NativeWindow.GetTitle(hWnd);
                if (string.IsNullOrWhiteSpace(title))
                    continue;

                int processId = NativeWindow.GetProcessId(hWnd);

                windows.Add(new SystemWindow
                {
                    Handle = new WindowHandle(hWnd),
                    Title = title,
                    ProcessId = processId,
                    ProcessName = GetProcessName(processId),
                });
            }

            return windows;
        }

        /// <summary>
        /// Bounds in physical pixels. Ignoring the borders leaves out the title bar too, so a stored
        /// offset means the same thing whatever chrome the window happens to have.
        /// Returns empty when the handle is not a live window, or is minimised.
        /// </summary>
        public Rectangle GetWindowBounds(WindowHandle handle, bool ignoreWindowBorders)
        {
            // Windows keeps a minimised one far off the screen, at a size of its own.
            if (NativeWindow.IsIconic(handle.Value))
                return Rectangle.Empty;

            if (ignoreWindowBorders)
                return NativeWindow.GetClientBounds(handle.Value);

            return NativeWindow.GetBounds(handle.Value);
        }

        public bool FocusWindow(WindowHandle handle)
        {
            IntPtr hWnd = handle.Value;

            if (hWnd == IntPtr.Zero)
                return false;

            if (NativeWindow.IsIconic(hWnd))
                NativeWindow.Restore(hWnd);

            if (!NativeWindow.SetForegroundWindow(hWnd))
                return false;

            return NativeWindow.GetForegroundWindow() == hWnd;
        }

        public bool ResizeWindow(WindowHandle handle, int width, int height, bool ignoreWindowBorders)
        {
            IntPtr hWnd = handle.Value;

            if (hWnd == IntPtr.Zero)
                return false;

            if (NativeWindow.IsIconic(hWnd))
                NativeWindow.Restore(hWnd);

            if (!ignoreWindowBorders)
                return NativeWindow.Resize(hWnd, width, height);

            Size frame = FrameOf(hWnd);
            if (!NativeWindow.Resize(hWnd, width + frame.Width, height + frame.Height))
                return false;

            // A menu that wraps onto another line, or a move onto a monitor with another scaling,
            // changes the title bar and borders as the window changes size.
            Size after = FrameOf(hWnd);
            if (after == frame)
                return true;

            return NativeWindow.Resize(hWnd, width + after.Width, height + after.Height);
        }

        public bool MoveWindow(WindowHandle handle, int x, int y)
        {
            IntPtr hWnd = handle.Value;

            if (hWnd == IntPtr.Zero)
                return false;

            if (NativeWindow.IsIconic(hWnd))
                NativeWindow.Restore(hWnd);

            return NativeWindow.Move(hWnd, x, y);
        }

        /// <summary>
        /// Asks the window to close, the way clicking its X does. Posted rather than sent, so an
        /// application that puts up "are you sure" cannot block the caller for ever.
        /// </summary>
        public bool CloseWindow(WindowHandle handle)
        {
            IntPtr hWnd = handle.Value;

            if (hWnd == IntPtr.Zero)
                return false;

            return NativeWindow.PostClose(hWnd);
        }

        public bool IsWindowOpen(WindowHandle handle)
        {
            IntPtr hWnd = handle.Value;

            return hWnd != IntPtr.Zero && NativeWindow.IsWindow(hWnd) && NativeWindow.IsWindowVisible(hWnd);
        }

        public TopLevelWindow GetWindowAt(Point point)
        {
            return Describe(NativeWindow.GetWindowAt(point));
        }

        public TopLevelWindow GetWindowInFront()
        {
            return Describe(NativeWindow.GetForegroundWindow());
        }

        public int GetProcessId(WindowHandle handle)
        {
            return NativeWindow.GetProcessId(handle.Value);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The title bar and borders: how much bigger the whole window is than its inside.
        private static Size FrameOf(IntPtr hWnd)
        {
            return NativeWindow.GetBounds(hWnd).Size - NativeWindow.GetClientBounds(hWnd).Size;
        }

        private static TopLevelWindow Describe(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
                return TopLevelWindow.None;

            return new TopLevelWindow(new WindowHandle(hWnd), NativeWindow.GetProcessId(hWnd), NativeWindow.GetTitle(hWnd));
        }

        private static string GetProcessName(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                return process.ProcessName;
            }
            catch
            {
                // Process exited between the enumeration and the lookup.
                return string.Empty;
            }
        }

    }
}
