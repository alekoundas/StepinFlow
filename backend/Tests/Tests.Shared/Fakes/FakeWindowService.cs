using System.Drawing;

using Core.Models.Business;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>
    /// The open windows a test gives it, front first, and what was done to them.
    /// Each has a title bar and borders around its inside, as on Windows.
    /// </summary>
    public sealed class FakeWindowService : IWindowService
    {
        private const int BORDER = 8;
        private const int TITLE_BAR = 31;

        private readonly List<SystemWindow> _windows = new List<SystemWindow>();
        private readonly Dictionary<WindowHandle, Rectangle> _insides = new Dictionary<WindowHandle, Rectangle>();

        public List<string> Actions { get; } = new List<string>();
        public int TimesListed { get; private set; }

        /// <summary>False is a window that refuses whatever it is asked.</summary>
        public bool Obeys { get; set; } = true;

        /// <summary>A maximised or fixed-size window: it says it resized and keeps its size.</summary>
        public bool KeepsItsSize { get; set; }

        /// <summary>False is a window that stays, asking whether to save.</summary>
        public bool ClosesWhenAsked { get; set; } = true;

        /// <summary>A minimised window has no size until it is brought back.</summary>
        public HashSet<WindowHandle> Minimised { get; } = new HashSet<WindowHandle>();

        /// <summary>The window under the cursor, wherever that is. Null is the top one at the point.</summary>
        public TopLevelWindow? Pointed { get; set; }

        /// <summary>The window keys go to: the last one focused, unless a test says otherwise.</summary>
        public TopLevelWindow InFront { get; set; } = TopLevelWindow.None;

        public FakeWindowService With(WindowHandle window, string processName, string title = "A window", Rectangle? inside = null, int processId = 1)
        {
            _windows.Add(new SystemWindow { Handle = window, ProcessId = processId, ProcessName = processName, Title = title });
            Place(window, inside ?? new Rectangle(0, 0, 800, 600));
            return this;
        }

        /// <summary>Puts the inside of a window somewhere, as a person dragging it would.</summary>
        public void Place(WindowHandle window, Rectangle inside)
        {
            _insides[window] = inside;
        }

        /// <summary>A window that has gone: closed, or its program ended.</summary>
        public void Remove(WindowHandle window)
        {
            _windows.RemoveAll(x => x.Handle == window);
            _insides.Remove(window);
        }

        public IReadOnlyList<SystemWindow> ListWindows()
        {
            TimesListed++;
            return _windows.Where(x => !string.IsNullOrWhiteSpace(x.Title)).ToList();
        }

        public TopLevelWindow GetWindowAt(Point point)
        {
            if (Pointed != null)
                return Pointed;

            SystemWindow? top = _windows.FirstOrDefault(x => GetWindowBounds(x.Handle, ignoreWindowBorders: false).Contains(point));
            if (top == null)
                return TopLevelWindow.None;

            return new TopLevelWindow(top.Handle, top.ProcessId, top.Title);
        }

        public TopLevelWindow GetWindowInFront()
        {
            return InFront;
        }

        public int GetProcessId(WindowHandle handle)
        {
            return _windows.FirstOrDefault(x => x.Handle == handle)?.ProcessId ?? 0;
        }

        public Rectangle GetWindowBounds(WindowHandle handle, bool ignoreWindowBorders)
        {
            if (Minimised.Contains(handle) || !_insides.TryGetValue(handle, out Rectangle inside))
                return Rectangle.Empty;

            if (ignoreWindowBorders)
                return inside;

            return WholeOf(inside);
        }

        public bool FocusWindow(WindowHandle handle)
        {
            Actions.Add("focus");

            SystemWindow? window = _windows.FirstOrDefault(x => x.Handle == handle);
            if (!Obeys || window == null)
                return false;

            Minimised.Remove(handle);
            _windows.Remove(window);
            _windows.Insert(0, window);
            InFront = new TopLevelWindow(window.Handle, window.ProcessId, window.Title);
            return true;
        }

        public bool ResizeWindow(WindowHandle handle, int width, int height, bool ignoreWindowBorders)
        {
            if (ignoreWindowBorders)
                Actions.Add($"resize {width}x{height} inside");
            else
                Actions.Add($"resize {width}x{height}");

            if (!Obeys || !_insides.TryGetValue(handle, out Rectangle inside))
                return false;

            Minimised.Remove(handle);
            if (KeepsItsSize)
                return true;

            if (ignoreWindowBorders)
                Place(handle, new Rectangle(inside.Location, new Size(width, height)));
            else
                Place(handle, InsideOf(new Rectangle(WholeOf(inside).Location, new Size(width, height))));

            return true;
        }

        public bool MoveWindow(WindowHandle handle, int x, int y)
        {
            Actions.Add($"move {x},{y}");

            if (!Obeys || !_insides.TryGetValue(handle, out Rectangle inside))
                return false;

            Minimised.Remove(handle);
            Place(handle, InsideOf(new Rectangle(new Point(x, y), WholeOf(inside).Size)));
            return true;
        }

        public bool CloseWindow(WindowHandle handle)
        {
            Actions.Add("close");

            if (!Obeys || !IsWindowOpen(handle))
                return false;

            if (ClosesWhenAsked)
                Remove(handle);

            return true;
        }

        public bool IsWindowOpen(WindowHandle handle)
        {
            return _insides.ContainsKey(handle);
        }

        private static Rectangle WholeOf(Rectangle inside)
        {
            return new Rectangle(inside.X - BORDER, inside.Y - TITLE_BAR, inside.Width + BORDER + BORDER, inside.Height + TITLE_BAR + BORDER);
        }

        private static Rectangle InsideOf(Rectangle whole)
        {
            return new Rectangle(whole.X + BORDER, whole.Y + TITLE_BAR, whole.Width - BORDER - BORDER, whole.Height - TITLE_BAR - BORDER);
        }
    }
}
