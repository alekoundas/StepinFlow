using System.Drawing;

using Core.Models.Business;
using Core.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The open windows a test gives it, front first and all of one size, and what was done to them.</summary>
    public sealed class FakeWindowService : IWindowService
    {
        private readonly List<SystemWindow> _windows = new List<SystemWindow>();

        public Rectangle Bounds { get; set; }
        public List<string> Actions { get; } = new List<string>();
        public WindowHandle Focused { get; private set; } = WindowHandle.None;
        public int TimesListed { get; private set; }

        // What focus, resize and move report: false is a window that refused.
        public bool Obeys { get; set; } = true;

        // A maximised or fixed-size window: it says it resized and keeps its size.
        public bool KeepsItsSize { get; set; }

        public FakeWindowService With(WindowHandle window, string processName, string title = "A window")
        {
            _windows.Add(new SystemWindow { Handle = window, ProcessName = processName, Title = title });
            return this;
        }

        public IReadOnlyList<SystemWindow> ListWindows()
        {
            TimesListed++;
            return _windows;
        }

        public Rectangle GetWindowBounds(WindowHandle handle, bool ignoreWindowBorders)
        {
            return Bounds;
        }

        // What a press lands on and what keys go to.
        public TopLevelWindow Pointed { get; set; } = TopLevelWindow.None;
        public TopLevelWindow InFront { get; set; } = TopLevelWindow.None;
        public int WindowProcessId { get; set; }

        public TopLevelWindow GetWindowAt(Point point)
        {
            return Pointed;
        }

        public TopLevelWindow GetWindowInFront()
        {
            return InFront;
        }

        public int GetProcessId(WindowHandle handle)
        {
            return WindowProcessId;
        }

        public bool FocusWindow(WindowHandle handle)
        {
            Actions.Add("focus");
            Focused = handle;
            return Obeys;
        }

        public bool ResizeWindow(WindowHandle handle, int width, int height, bool ignoreWindowBorders)
        {
            if (ignoreWindowBorders)
                Actions.Add($"resize {width}x{height} inside");
            else
                Actions.Add($"resize {width}x{height}");

            if (Obeys && !KeepsItsSize)
                Bounds = new Rectangle(Bounds.X, Bounds.Y, width, height);

            return Obeys;
        }

        public bool MoveWindow(WindowHandle handle, int x, int y)
        {
            Actions.Add($"move {x},{y}");
            return Obeys;
        }

        // A window that goes when asked, or one that stays, asking whether to save. Closed is also what
        // ending its program does.
        public bool ClosesWhenAsked { get; set; } = true;
        public bool IsClosed { get; set; }

        public bool CloseWindow(WindowHandle handle)
        {
            Actions.Add("close");

            if (Obeys && ClosesWhenAsked)
                IsClosed = true;

            return Obeys;
        }

        public bool IsWindowOpen(WindowHandle handle)
        {
            return handle.IsValid && !IsClosed;
        }
    }
}
