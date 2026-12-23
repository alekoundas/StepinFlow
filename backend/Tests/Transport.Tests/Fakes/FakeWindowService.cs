using System.Drawing;

using Core.Models.Business;
using Core.Ports;

namespace Transport.Tests.Fakes
{
    /// <summary>
    /// The open windows a test gives it, front first. The whole of each is 16 wider and 39 higher
    /// than its inside, and a minimised one has no size until it is brought to the front.
    /// </summary>
    public sealed class FakeWindowService : IWindowService
    {
        private readonly List<SystemWindow> _windows = new List<SystemWindow>();
        private readonly Dictionary<WindowHandle, Rectangle> _insides = new Dictionary<WindowHandle, Rectangle>();

        public HashSet<WindowHandle> Minimised { get; } = new HashSet<WindowHandle>();

        public FakeWindowService With(int window, string processName, string title, Rectangle inside)
        {
            _windows.Add(new SystemWindow { Handle = new WindowHandle(window), ProcessId = window, ProcessName = processName, Title = title });
            _insides[new WindowHandle(window)] = inside;
            return this;
        }

        public IReadOnlyList<SystemWindow> ListWindows()
        {
            return _windows;
        }

        public Rectangle GetWindowBounds(WindowHandle handle, bool ignoreWindowBorders)
        {
            if (Minimised.Contains(handle))
                return Rectangle.Empty;

            Rectangle inside = _insides[handle];
            if (ignoreWindowBorders)
                return inside;

            return new Rectangle(inside.X - 8, inside.Y - 31, inside.Width + 16, inside.Height + 39);
        }

        public bool FocusWindow(WindowHandle handle)
        {
            Minimised.Remove(handle);
            return true;
        }

        public TopLevelWindow GetWindowAt(Point point)
        {
            throw new NotImplementedException();
        }

        public TopLevelWindow GetWindowInFront()
        {
            throw new NotImplementedException();
        }

        public int GetProcessId(WindowHandle handle)
        {
            throw new NotImplementedException();
        }

        public bool ResizeWindow(WindowHandle handle, int width, int height, bool ignoreWindowBorders)
        {
            throw new NotImplementedException();
        }

        public bool MoveWindow(WindowHandle handle, int x, int y)
        {
            throw new NotImplementedException();
        }

        public bool CloseWindow(WindowHandle handle)
        {
            throw new NotImplementedException();
        }

        public bool IsWindowOpen(WindowHandle handle)
        {
            throw new NotImplementedException();
        }
    }
}
