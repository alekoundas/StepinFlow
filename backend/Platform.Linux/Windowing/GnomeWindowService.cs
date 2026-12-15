using Core.Models.Business;
using Core.Ports;
using System.Drawing;

namespace Platform.Linux.Windowing
{
    /// <summary>
    /// Stands in until phase 16.1's extension for GNOME Shell: finds no window and refuses to change
    /// one.
    /// </summary>
    public sealed class GnomeWindowService : IWindowService
    {
        private const string NOT_ON_GNOME_YET = "Focusing, moving, resizing and closing windows is not available on GNOME yet.";

        public IReadOnlyList<WindowHandle> FindWindows(WindowQuery query)
        {
            return [];
        }

        public WindowHandle FindWindow(WindowQuery query)
        {
            return WindowHandle.None;
        }

        public IReadOnlyList<WindowMatch> FindWindowMatches(WindowQuery query)
        {
            return [];
        }

        public IReadOnlyList<SystemWindow> GetApplicationWindows()
        {
            return [];
        }

        public TopLevelWindow GetWindowAt(Point point)
        {
            return TopLevelWindow.None;
        }

        public TopLevelWindow GetWindowInFront()
        {
            return TopLevelWindow.None;
        }

        public int GetProcessId(WindowHandle handle)
        {
            return 0;
        }

        public Rectangle GetWindowBounds(WindowHandle handle, bool ignoreWindowBorders)
        {
            return Rectangle.Empty;
        }

        public bool FocusWindow(WindowHandle handle)
        {
            throw new PlatformNotSupportedException(NOT_ON_GNOME_YET);
        }

        public bool ResizeWindow(WindowHandle handle, int width, int height, bool ignoreWindowBorders)
        {
            throw new PlatformNotSupportedException(NOT_ON_GNOME_YET);
        }

        public bool MoveWindow(WindowHandle handle, int x, int y)
        {
            throw new PlatformNotSupportedException(NOT_ON_GNOME_YET);
        }

        public bool CloseWindow(WindowHandle handle)
        {
            throw new PlatformNotSupportedException(NOT_ON_GNOME_YET);
        }

        public bool IsWindowOpen(WindowHandle handle)
        {
            return false;
        }
    }
}
