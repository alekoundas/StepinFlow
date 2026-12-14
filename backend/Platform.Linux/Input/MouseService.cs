using Core.Ports;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Screen;
using System.Drawing;

namespace Platform.Linux.Input
{
    /// <summary>
    /// The pointer through the RemoteDesktop session.
    /// Comes from the streams cursor metadata, moved by the session absolute move, and a notch lines from the desktop settings.
    /// </summary>
    public sealed class MouseService : IMouseService
    {
        private const string NOWHERE_KNOWN = "Where the pointer is is not known: no shared monitor shows it and no step has moved it. A Move step before this one puts it somewhere known.";
        private const uint LINES_PER_NOTCH = 3; // What GNOME and most toolkits scroll, and KDE's own default.
        private const int MOVE_TRUST_MS = 300; // A move takes an image or two to show in the cursor metadata, at 10 images a second.

        private readonly RemoteDesktopSession _session;
        private readonly TimeProvider _timeProvider;

        // GNOME reads an absolute move in the stream's pixels, KDE in its logical units as the spec
        // has it (checked at 200%: the two only differ at a scale other than 100%).
        private readonly bool _isMoveInPixels = LinuxDesktop.IsGnome();

        private readonly Lock _lock = new Lock();
        private Point? _movedTo;
        private long _movedAt;

        public MouseService(RemoteDesktopSession session, TimeProvider timeProvider)
        {
            _session = session;
            _timeProvider = timeProvider;
        }

        // Where a move just put it, as the metadata lags an image or two behind; otherwise where
        // the metadata says, and where the last move put it when no stream shows it.
        public Point CursorPosition()
        {
            lock (_lock)
            {
                if (_movedTo.HasValue && _timeProvider.GetElapsedTime(_movedAt).TotalMilliseconds < MOVE_TRUST_MS)
                    return _movedTo.Value;
            }

            Point? seen = _session.Streams().SeenPointer();
            if (seen.HasValue)
                return seen.Value;

            lock (_lock)
            {
                if (_movedTo.HasValue)
                    return _movedTo.Value;
            }

            throw new InvalidOperationException(NOWHERE_KNOWN);
        }

        // False when no shared monitor holds the point.
        public bool MoveCursor(int x, int y)
        {
            Point physical = new Point(x, y);

            SharedMonitor? monitor = MonitorLayout.MonitorAt(_session.Streams().Monitors(), physical);
            if (monitor == null)
                return false;

            PointF onStream = MonitorLayout.ToStreamLogical(monitor, physical);
            if (_isMoveInPixels)
                onStream = MonitorLayout.ToStreamPixels(monitor, physical);

            _session.MovePointer(monitor, onStream);

            lock (_lock)
            {
                _movedTo = physical;
                _movedAt = _timeProvider.GetTimestamp();
            }

            return true;
        }

        // Both ways alike: KDE has the one setting, and GNOME none.
        public uint ScrollPerNotch(bool isHorizontal)
        {
            return ScrollSettings.LinesPerNotch() ?? LINES_PER_NOTCH;
        }

        // The cursor metadata is only as fresh as the stream's last image, so the streams stay awake.
        public void StartFollowingCursor()
        {
            _session.StartFollowingPointer();
        }

        public void StopFollowingCursor()
        {
            _session.StopFollowingPointer();
        }
    }
}
