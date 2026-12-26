using Core.Models.Business;
using Platform.Linux.Models;
using Platform.Linux.Native;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Platform.Linux.Screen
{
    /// <summary>
    /// What an open session's ScreenCast streams show, one per shared monitor: the newest image of
    /// each, which the C library keeps, and where the pointer is from their cursor metadata. They
    /// pause after a few seconds unused, so the desktop stops copying images off the graphics card,
    /// and the next screenshot resumes them. While the hook listens they follow the pointer: awake,
    /// at twice the rate, so a press is placed where it happened.
    /// </summary>
    internal sealed class ScreenCastStreams
    {
        private const int MAX_FPS = 10;
        private const int FOLLOWING_FPS = 20;
        private const int FIRST_IMAGE_TIMEOUT_MS = 5_000;
        private const int FRESH_IMAGE_TIMEOUT_MS = 1_000;
        private const int IDLE_PAUSE_MS = 5_000;
        private const int RATE_SETTLE_MS = 2_000; // A stop that a start follows, as F3 opening the overlay, keeps the rate.
        private const int POLL_MS = 10;

        private readonly nint _screen;
        private readonly List<ScreenCastStream> _streams;
        private readonly ulong[] _sequenceAtResume;
        private readonly Action<string> _onFailed;
        private readonly Func<bool> _isFollowed;
        private readonly TimeProvider _timeProvider;

        // Guards the rest and every call into the C library, so closing never meets a copy.
        private readonly Lock _lock = new Lock();

        private List<SharedMonitor> _monitors = new List<SharedMonitor>();
        private List<Size> _layoutSizes = new List<Size>();
        private ITimer? _idleTimer;
        private bool _isPaused;
        private long _lastUse;
        private long _lastFollowed;
        private int _maxFps = MAX_FPS;
        private bool _isClosed;
        private string _whyClosed = string.Empty;

        private ScreenCastStreams(nint screen, List<ScreenCastStream> streams, Action<string> onFailed, Func<bool> isFollowed, TimeProvider timeProvider)
        {
            _screen = screen;
            _streams = streams;
            _sequenceAtResume = new ulong[streams.Count];
            _onFailed = onFailed;
            _isFollowed = isFollowed;
            _timeProvider = timeProvider;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>
        /// Receives the streams through PipeWire, from the descriptor OpenPipeWireRemote gave, and
        /// waits for each one's first image. onFailed hears, with why, when a stream fails later;
        /// isFollowed says whether anything follows the pointer.
        /// </summary>
        public static async Task<ScreenCastStreams> OpenAsync(SafeHandle pipeWire, List<ScreenCastStream> streams, Action<string> onFailed, Func<bool> isFollowed, TimeProvider timeProvider, CancellationToken ct)
        {
            if (streams.Count == 0)
                throw new InvalidOperationException("No monitor was shared in the desktop's dialog.");

            nint screen = NativeScreen.Open(pipeWire, out string error);
            if (screen == 0)
                throw new InvalidOperationException("PipeWire could not be reached for the screen: " + error);

            ScreenCastStreams opened = new ScreenCastStreams(screen, streams, onFailed, isFollowed, timeProvider);
            try
            {
                foreach (ScreenCastStream stream in streams)
                {
                    if (NativeScreen.AddStream(screen, stream.NodeId, MAX_FPS) < 0)
                        throw new InvalidOperationException("The screen's stream could not be received.");
                }

                await opened.WaitForFirstImagesAsync(ct);
                opened.Begin();
                return opened;
            }
            catch
            {
                opened.Close(string.Empty);
                throw;
            }
        }

        /// <summary>The shared monitors, in physical pixels.</summary>
        public IReadOnlyList<SharedMonitor> Monitors()
        {
            Use();
            ThrowIfUnusable();

            lock (_lock)
            {
                ThrowIfClosed();
                RefreshLayout();
                return _monitors;
            }
        }

        /// <summary>A rectangle of the screen in physical pixels, as BGRA rows; black where no shared monitor is.</summary>
        public RawImage Capture(Rectangle physical)
        {
            if (physical.Width <= 0 || physical.Height <= 0)
                return new RawImage();

            Use();
            ThrowIfUnusable();
            WaitForFreshImages(physical);

            RawImage image = new RawImage
            {
                Pixels = new byte[physical.Width * physical.Height * 4],
                Width = physical.Width,
                Height = physical.Height,
                Stride = physical.Width * 4,
            };

            lock (_lock)
            {
                ThrowIfClosed();
                RefreshLayout();

                foreach (SharedMonitor monitor in _monitors)
                {
                    Rectangle overlap = Rectangle.Intersect(monitor.Bounds, physical);
                    if (overlap.Width <= 0 || overlap.Height <= 0)
                        continue;

                    Rectangle onStream = new Rectangle(overlap.X - monitor.Bounds.X, overlap.Y - monitor.Bounds.Y, overlap.Width, overlap.Height);
                    if (overlap == physical)
                    {
                        NativeScreen.Copy(_screen, monitor.StreamIndex, onStream, image.Pixels);
                        continue;
                    }

                    byte[] part = new byte[overlap.Width * overlap.Height * 4];
                    NativeScreen.Copy(_screen, monitor.StreamIndex, onStream, part);

                    int row = overlap.Width * 4;
                    for (int y = 0; y < overlap.Height; y++)
                        Buffer.BlockCopy(part, y * row, image.Pixels, ((overlap.Y - physical.Y + y) * physical.Width + overlap.X - physical.X) * 4, row);
                }
            }

            return image;
        }

        /// <summary>Where the cursor metadata puts the pointer, in physical pixels; null when no stream shows it.</summary>
        public Point? SeenPointer()
        {
            Use();
            ThrowIfUnusable();

            Rectangle everywhere;
            lock (_lock)
                everywhere = MonitorLayout.VirtualBounds(_monitors);

            WaitForFreshImages(everywhere);

            lock (_lock)
            {
                ThrowIfClosed();

                foreach (SharedMonitor monitor in _monitors)
                {
                    Point? onStream = NativeScreen.Cursor(_screen, monitor.StreamIndex);
                    if (onStream.HasValue)
                        return MonitorLayout.ToPhysical(monitor, onStream.Value);
                }
            }

            return null;
        }

        /// <summary>
        /// Wakes the streams and raises them to the listening rate, as something starts following the
        /// pointer. The idle tick keeps them so while isFollowed says, then lowers the rate.
        /// </summary>
        public void Follow()
        {
            Use();

            lock (_lock)
            {
                if (_isClosed)
                    return;

                _lastFollowed = _timeProvider.GetTimestamp();
                SetMaxFps(FOLLOWING_FPS);
            }
        }

        /// <summary>Stops the streams; every call after throws why. Closing again only changes the why.</summary>
        public void Close(string why)
        {
            lock (_lock)
                CloseLocked(why);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Until every stream has sent an image, which gives each monitor its size; five seconds at most.
        private async Task WaitForFirstImagesAsync(CancellationToken ct)
        {
            long began = _timeProvider.GetTimestamp();

            while (true)
            {
                bool hasAll = true;
                for (int i = 0; i < _streams.Count; i++)
                {
                    if (NativeScreen.State(_screen, i, out string error) == NativeScreen.STATE_FAILED)
                        throw new InvalidOperationException("The screen's stream failed: " + error);
                    if (NativeScreen.Image(_screen, i, out Size _) == 0)
                        hasAll = false;
                }

                if (hasAll)
                    return;
                if (_timeProvider.GetElapsedTime(began).TotalMilliseconds >= FIRST_IMAGE_TIMEOUT_MS)
                    throw new InvalidOperationException("The screen's stream sent no image within five seconds.");

                await Task.Delay(TimeSpan.FromMilliseconds(POLL_MS), _timeProvider, ct);
            }
        }

        // The monitors from the first images, and the idle pause from now. Something may follow the
        // pointer already, as when desktop control is allowed while the overlay is open.
        private void Begin()
        {
            lock (_lock)
            {
                RefreshLayout();
                _lastUse = _timeProvider.GetTimestamp();
                _lastFollowed = _lastUse;
                if (_isFollowed())
                    SetMaxFps(FOLLOWING_FPS);

                foreach (SharedMonitor monitor in _monitors)
                    Console.Error.WriteLine($"[ScreenCast] {monitor.DeviceId}: node {monitor.NodeId}, logical {monitor.LogicalBounds}, physical {monitor.Bounds}.");
            }

            _idleTimer = _timeProvider.CreateTimer(OnIdleTick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        }

        // Notes the use for the idle pause, and resumes paused streams. The images from before the
        // pause are stale, so each stream's count is kept, to wait for a newer one.
        private void Use()
        {
            lock (_lock)
            {
                _lastUse = _timeProvider.GetTimestamp();
                if (!_isPaused || _isClosed)
                    return;

                for (int i = 0; i < _streams.Count; i++)
                    _sequenceAtResume[i] = NativeScreen.Image(_screen, i, out Size _);

                NativeScreen.SetActive(_screen, true);
                _isPaused = false;
            }
        }

        // Waits for an image newer than the resume on each stream the rectangle touches, and settles
        // for the old one if none comes.
        private void WaitForFreshImages(Rectangle physical)
        {
            long began = _timeProvider.GetTimestamp();

            while (true)
            {
                bool isFresh = true;
                lock (_lock)
                {
                    if (_isClosed)
                        return;

                    foreach (SharedMonitor monitor in _monitors)
                    {
                        if (monitor.Bounds.IntersectsWith(physical) && NativeScreen.Image(_screen, monitor.StreamIndex, out Size _) <= _sequenceAtResume[monitor.StreamIndex])
                            isFresh = false;
                    }

                    if (!isFresh && _timeProvider.GetElapsedTime(began).TotalMilliseconds >= FRESH_IMAGE_TIMEOUT_MS)
                    {
                        Console.Error.WriteLine("[ScreenCast] No new image came within a second of resuming; the last one stands in.");
                        Array.Clear(_sequenceAtResume);
                        return;
                    }
                }

                if (isFresh)
                    return;

                Thread.Sleep(POLL_MS);
            }
        }

        // Under _lock. The monitors again when a stream's image changed size, as it does when the
        // person changes the resolution or the scale.
        private void RefreshLayout()
        {
            List<Size> sizes = new List<Size>();
            for (int i = 0; i < _streams.Count; i++)
            {
                NativeScreen.Image(_screen, i, out Size size);
                sizes.Add(size);
            }

            if (sizes.SequenceEqual(_layoutSizes))
                return;

            List<WaylandOutput>? outputs = NativeWayland.ReadOutputs(out string error);
            if (outputs == null)
                Console.Error.WriteLine("[ScreenCast] The monitors are named by stream: " + error);

            _monitors = MonitorLayout.Build(_streams, sizes, outputs ?? new List<WaylandOutput>());
            _layoutSizes = sizes;
        }

        // A stream that failed ends the whole session: the session closes these streams with its own
        // why, which is what the caller hears.
        private void ThrowIfUnusable()
        {
            string failed = string.Empty;
            lock (_lock)
            {
                ThrowIfClosed();

                for (int i = 0; i < _streams.Count && failed.Length == 0; i++)
                {
                    if (NativeScreen.State(_screen, i, out string error) == NativeScreen.STATE_FAILED)
                        failed = "The screen's stream failed: " + error;
                }

                if (failed.Length == 0)
                    return;

                CloseLocked(failed);
            }

            _onFailed(failed);

            lock (_lock)
                ThrowIfClosed();
        }

        // Under _lock.
        private void ThrowIfClosed()
        {
            if (_isClosed)
                throw new InvalidOperationException(_whyClosed);
        }

        // Under _lock. Keeps the newest why, and stops the streams the first time only.
        private void CloseLocked(string why)
        {
            if (why.Length > 0)
                _whyClosed = why;
            if (_isClosed)
                return;

            _isClosed = true;
            _idleTimer?.Dispose();
            NativeScreen.Close(_screen);
        }

        // Each second: keeps the streams awake while something follows the pointer, lowers the rate
        // two seconds after the last one stopped, and pauses them once they have gone five seconds
        // unused.
        private void OnIdleTick(object? state)
        {
            lock (_lock)
            {
                if (_isClosed)
                    return;

                if (_isFollowed())
                {
                    _lastFollowed = _timeProvider.GetTimestamp();
                    _lastUse = _lastFollowed;
                    return;
                }

                if (_isPaused)
                    return;

                if (_maxFps != MAX_FPS && _timeProvider.GetElapsedTime(_lastFollowed).TotalMilliseconds >= RATE_SETTLE_MS)
                    SetMaxFps(MAX_FPS);

                if (_timeProvider.GetElapsedTime(_lastUse).TotalMilliseconds < IDLE_PAUSE_MS)
                    return;

                NativeScreen.SetActive(_screen, false);
                _isPaused = true;
            }
        }

        // Under _lock. Each stream asks for its format again with the new cap, in the same session and
        // with no dialog. Kept at the old rate where the streams refuse.
        private void SetMaxFps(int maxFps)
        {
            if (_maxFps == maxFps)
                return;

            if (NativeScreen.SetMaxFps(_screen, maxFps) < 0)
            {
                Console.Error.WriteLine($"[ScreenCast] The streams stay at {_maxFps} images a second: {maxFps} was refused.");
                return;
            }

            Console.Error.WriteLine($"[ScreenCast] At most {maxFps} images a second.");
            _maxFps = maxFps;
        }
    }
}
