using Core.Helpers;
using Core.Models.Business;
using Core.Ports;
using Platform.Linux.Models;
using Platform.Linux.Processes;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Screen;
using Platform.Linux.Windowing.Enums;
using Platform.Linux.Windowing.Models;
using System.Drawing;

namespace Platform.Linux.Windowing
{
    /// <summary>
    /// Every program's windows on GNOME and KDE, X11 and Wayland ones alike, through StepinFlow's
    /// script in the window manager. Their places are in physical pixels only once desktop control has
    /// shared the monitors, so finding a window works without it and measuring one does not.
    /// </summary>
    internal sealed class WindowService : IWindowService
    {
        // A Wayland window changes size once its program has drawn itself anew.
        private const int POLL_MS = 20;
        private const int TAKES_SIZE_WITHIN_MS = 500;
        private const int SETTLES_WITHIN_MS = 1_000;
        private const int SETTLED_AFTER_MS = 200;

        // A program under Wine or Proton is asked to take the keys, and does so itself.
        private const int TAKES_KEYS_WITHIN_MS = 500;

        private readonly IWindowScript _script;
        private readonly ProcessTable _processes;
        private readonly Func<IReadOnlyList<SharedMonitor>> _monitors;
        private readonly TimeProvider _timeProvider;

        // KWin names a window by a UUID, which a handle has no room for: a handle is the window's
        // place in this list, counted from 1.
        private readonly Lock _lock = new Lock();
        private readonly List<string> _windowIds = new List<string>();

        // Why the last question of a recording had no answer.
        private string _whyNotRead = string.Empty;

        public WindowService(IWindowScript script, ProcessTable processes, RemoteDesktopSession session, TimeProvider timeProvider)
            : this(script, processes, () => session.Streams().Monitors(), timeProvider)
        {
        }

        /// <summary>For a test, which brings monitors of its own.</summary>
        public WindowService(IWindowScript script, ProcessTable processes, Func<IReadOnlyList<SharedMonitor>> monitors, TimeProvider timeProvider)
        {
            _script = script;
            _processes = processes;
            _monitors = monitors;
            _timeProvider = timeProvider;
        }


        // ================================================================
        // Public methods
        // ================================================================

        // The minimised ones last, as Windows has them.
        public IReadOnlyList<SystemWindow> ListWindows()
        {
            return _script.Ask(new WindowRequest { Type = WindowRequestTypeEnum.LIST })
                .Where(x => !string.IsNullOrWhiteSpace(x.Title))
                .OrderBy(x => x.IsMinimized)
                .Select(x => new SystemWindow
                {
                    Handle = HandleOf(x),
                    Title = x.Title,
                    ProcessId = x.ProcessId,
                    ProcessName = ProgramOf(x),
                    WindowClass = x.WindowClass,
                })
                .ToList();
        }

        public TopLevelWindow GetWindowAt(Point point)
        {
            return Describe(WindowAt(point));
        }

        public TopLevelWindow GetWindowInFront()
        {
            try
            {
                return Describe(_script.Ask(new WindowRequest { Type = WindowRequestTypeEnum.FRONT }).FirstOrDefault());
            }
            catch (Exception ex)
            {
                LogNotRead(ex);
                return TopLevelWindow.None;
            }
        }

        public int GetProcessId(WindowHandle handle)
        {
            return Ask(WindowRequestTypeEnum.FIND, handle)?.ProcessId ?? 0;
        }

        public Rectangle GetWindowBounds(WindowHandle handle, bool ignoreWindowBorders)
        {
            DesktopWindow? window = Ask(WindowRequestTypeEnum.FIND, handle);
            if (window == null)
                return Rectangle.Empty;

            return BoundsOf(window, ignoreWindowBorders);
        }

        public bool FocusWindow(WindowHandle handle)
        {
            DesktopWindow? window = Ask(WindowRequestTypeEnum.FOCUS, handle);

            long began = _timeProvider.GetTimestamp();
            while (window != null && !window.IsInFront && _timeProvider.GetElapsedTime(began).TotalMilliseconds < TAKES_KEYS_WITHIN_MS)
            {
                Thread.Sleep(POLL_MS);
                window = Ask(WindowRequestTypeEnum.FIND, handle);
            }

            return window != null && window.IsInFront;
        }

        // As on Windows, true says the window was told: one whose size is fixed keeps it.
        public bool ResizeWindow(WindowHandle handle, int width, int height, bool ignoreWindowBorders)
        {
            IReadOnlyList<SharedMonitor> monitors = _monitors();

            DesktopWindow? window = Restored(handle);
            if (window == null)
                return false;

            SizeF wanted = MonitorLayout.ToLogical(monitors, new Size(width, height), window.Outside);

            if (Resize(window, wanted, ignoreWindowBorders))
                return true;

            // The title bar and borders can change as the window changes size, so once more around
            // the ones it has now.
            window = Ask(WindowRequestTypeEnum.FIND, handle);
            if (window == null)
                return false;

            Resize(window, wanted, ignoreWindowBorders);
            return true;
        }

        public bool MoveWindow(WindowHandle handle, int x, int y)
        {
            PointF corner = MonitorLayout.ToLogical(_monitors(), new Point(x, y));

            DesktopWindow? window = Restored(handle);
            if (window == null)
                return false;

            return Place(window, new RectangleF(corner, window.Outside.Size)) != null;
        }

        public bool CloseWindow(WindowHandle handle)
        {
            DesktopWindow? window = Ask(WindowRequestTypeEnum.CLOSE, handle);
            return window != null && window.IsCloseable;
        }

        public bool IsWindowOpen(WindowHandle handle)
        {
            return Ask(WindowRequestTypeEnum.FIND, handle) != null;
        }

        /// <summary>
        /// The window as the window manager has it, for the tab service, which finds it among its
        /// program's by its title. Null when it is not open.
        /// </summary>
        public DesktopWindow? WindowOf(WindowHandle handle)
        {
            return Ask(WindowRequestTypeEnum.FIND, handle);
        }

        /// <summary>
        /// The window at a point in physical pixels as the window manager has it, for what a press there
        /// landed on. Null when there is none, or when the window manager does not answer.
        /// </summary>
        public DesktopWindow? WindowAt(Point point)
        {
            try
            {
                PointF logical = MonitorLayout.ToLogical(_monitors(), point);
                return _script.Ask(new WindowRequest { Type = WindowRequestTypeEnum.AT, X = logical.X, Y = logical.Y }).FirstOrDefault();
            }
            catch (Exception ex)
            {
                LogNotRead(ex);
                return null;
            }
        }

        /// <summary>Where it is in physical pixels. Empty when minimised, as there is nothing of it to see.</summary>
        public Rectangle BoundsOf(DesktopWindow window, bool ignoreWindowBorders)
        {
            if (window.IsMinimized)
                return Rectangle.Empty;

            if (ignoreWindowBorders)
                return MonitorLayout.ToPhysical(_monitors(), window.Inside);

            return MonitorLayout.ToPhysical(_monitors(), window.Outside);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The window's class where its process is not known: one of another account, say.
        private string ProgramOf(DesktopWindow window)
        {
            string program = _processes.NameOf(window.ProcessId);
            if (program.Length > 0)
                return program;

            return ProcessNameHelper.WithoutEnding(window.WindowClass);
        }

        // Out of the taskbar, full screen, maximised or a tile: there its size is not its own, and the
        // window manager puts it back where it was as it leaves.
        private DesktopWindow? Restored(WindowHandle handle)
        {
            DesktopWindow? window = Ask(WindowRequestTypeEnum.FIND, handle);
            if (window == null || (!window.IsMinimized && !window.IsFilling))
                return window;

            window = Ask(WindowRequestTypeEnum.RESTORE, handle);

            long began = _timeProvider.GetTimestamp();
            long changedAt = began;
            while (window != null && _timeProvider.GetElapsedTime(changedAt).TotalMilliseconds < SETTLED_AFTER_MS && _timeProvider.GetElapsedTime(began).TotalMilliseconds < SETTLES_WITHIN_MS)
            {
                Thread.Sleep(POLL_MS);

                DesktopWindow? now = Ask(WindowRequestTypeEnum.FIND, handle);
                if (now != null && (now.Outside != window.Outside || now.Inside != window.Inside))
                    changedAt = _timeProvider.GetTimestamp();

                window = now;
            }

            return window;
        }

        // Whether it took the size. One between two pixels of its own is as near as it gets.
        private bool Resize(DesktopWindow window, SizeF wanted, bool ignoreWindowBorders)
        {
            SizeF size = wanted;
            if (ignoreWindowBorders)
                size += window.Outside.Size - window.Inside.Size;

            DesktopWindow? now = Place(window, new RectangleF(window.Outside.Location, size));

            long began = _timeProvider.GetTimestamp();
            while (now != null)
            {
                SizeF taken = now.Outside.Size;
                if (ignoreWindowBorders)
                    taken = now.Inside.Size;

                if (Math.Abs(taken.Width - wanted.Width) < 1 && Math.Abs(taken.Height - wanted.Height) < 1)
                    return true;

                if (_timeProvider.GetElapsedTime(began).TotalMilliseconds >= TAKES_SIZE_WITHIN_MS)
                    return false;

                Thread.Sleep(POLL_MS);
                now = _script.Ask(new WindowRequest { Type = WindowRequestTypeEnum.FIND, WindowId = window.Id }).FirstOrDefault();
            }

            return false;
        }

        private DesktopWindow? Place(DesktopWindow window, RectangleF outside)
        {
            return _script.Ask(new WindowRequest
            {
                Type = WindowRequestTypeEnum.PLACE,
                WindowId = window.Id,
                X = outside.X,
                Y = outside.Y,
                Width = outside.Width,
                Height = outside.Height,
            }).FirstOrDefault();
        }

        // Null when the window is not there.
        private DesktopWindow? Ask(WindowRequestTypeEnum type, WindowHandle handle)
        {
            string? windowId = IdOf(handle);
            if (windowId == null)
                return null;

            return _script.Ask(new WindowRequest { Type = type, WindowId = windowId }).FirstOrDefault();
        }

        private TopLevelWindow Describe(DesktopWindow? window)
        {
            if (window == null)
                return TopLevelWindow.None;

            return new TopLevelWindow(HandleOf(window), window.ProcessId, window.Title);
        }

        // A recording asks inside the input hook, which an exception would end. It asks at every press,
        // so the same reason is logged once.
        private void LogNotRead(Exception ex)
        {
            if (ex.Message != _whyNotRead)
                Console.Error.WriteLine("[Windows] The window under the pointer or in front could not be read: " + ex.Message);

            _whyNotRead = ex.Message;
        }

        private WindowHandle HandleOf(DesktopWindow window)
        {
            lock (_lock)
            {
                int place = _windowIds.IndexOf(window.Id);
                if (place < 0)
                {
                    place = _windowIds.Count;
                    _windowIds.Add(window.Id);
                }

                return new WindowHandle(place + 1);
            }
        }

        private string? IdOf(WindowHandle handle)
        {
            lock (_lock)
            {
                if (handle.Value < 1 || handle.Value > _windowIds.Count)
                    return null;

                return _windowIds[(int)handle.Value - 1];
            }
        }
    }
}
