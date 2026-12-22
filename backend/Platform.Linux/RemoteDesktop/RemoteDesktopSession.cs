using Microsoft.Win32.SafeHandles;
using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.Screen;
using Platform.Linux.SystemPermission.Desktop;
using System.Collections.Concurrent;
using System.Drawing;
using System.Threading.Channels;
using Tmds.DBus.Protocol;

namespace Platform.Linux.RemoteDesktop
{
    /// <summary>
    /// The one RemoteDesktop session that screenshots and presses share, with ScreenCast monitors, so one permission dialog covers both. 
    /// </summary>
    public sealed class RemoteDesktopSession : IDisposable
    {
        private const int ANSWER_WAIT_MS = 5000; // The portal answers a press in a millisecond or so; one with no answer by then is stuck.
        private const int ENDED_CHECK_MS = 100;  // How often a wait for the presses looks whether the session is still open

        private const string UNTIL_ALLOWED = " StepinFlow cannot see the screen or press keys until it is allowed on Home.";
        private const string OFF = "Desktop control is off." + UNTIL_ALLOWED;

        private readonly TimeProvider _timeProvider;
        private readonly string _unsupportedReason;
        private readonly CancellationTokenSource _disposing = new CancellationTokenSource();

        // Guards the open session; never held over a D-Bus call or a stream.
        private readonly Lock _lock = new Lock();

        private Session? _session;
        private string _whyNotOpen = OFF;
        private bool _isDisposed;

        // How many follow the pointer. While any do, the streams stay awake, at the listening rate.
        private int _pointerFollowers;

        public RemoteDesktopSession(TimeProvider timeProvider)
        {
            _timeProvider = timeProvider;
            _unsupportedReason = LinuxDesktop.UnsupportedReason();
        }


        // ================================================================
        // Public methods: opening the session
        // ================================================================

        /// <summary>Why this desktop gives StepinFlow no session, in a sentence for the person; empty when it does.</summary>
        public string UnsupportedReason()
        {
            return _unsupportedReason;
        }

        /// <summary>Whether a session is open.</summary>
        public bool IsOpen()
        {
            lock (_lock)
                return _session != null;
        }

        /// <summary>
        /// Opens the session: 
        /// Connects to D-Bus and asks the desktop for the keyboard, the mouse and the monitors, which brings up its permission dialog.
        /// Then starts receiving the monitors images. Disposing cancels it, dialog and all.
        /// </summary>
        public async Task OpenAsync(Action<string> onEnded, CancellationToken ct)
        {
            // One session at a time, and none on a desktop StepinFlow does not drive.
            lock (_lock)
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);
                if (_session != null)
                    throw new InvalidOperationException("A session is open already.");

                _whyNotOpen = OFF;
            }

            if (_unsupportedReason.Length > 0)
                throw new InvalidOperationException(_unsupportedReason);

            long began = _timeProvider.GetTimestamp();
            using CancellationTokenSource cancel = CancellationTokenSource.CreateLinkedTokenSource(ct, _disposing.Token);

            // The persons session bus, where the desktop services listen. each session has a connection of its own.
            string? address = DBusAddress.Session;
            if (string.IsNullOrEmpty(address))
                throw new InvalidOperationException("This session has no D-Bus session bus, which desktop control goes through.");

            Session session = new Session { Connection = new DBusConnection(address), OnEnded = onEnded };

            try
            {
                await ConnectAsync(session, cancel.Token);
                List<ScreenCastStream> streams = await AskAsync(session, cancel.Token);
                await OpenStreamsAsync(session, streams, cancel.Token);

                // Kept, unless the desktop ended it while it opened or StepinFlow is closing.
                lock (_lock)
                {
                    if (session.IsEnded)
                        throw new InvalidOperationException(session.EndedReason);
                    ObjectDisposedException.ThrowIf(_isDisposed, this);
                    if (_session != null)
                        throw new InvalidOperationException("A session is open already.");

                    _session = session;
                }

                _ = SendPressesAsync(session);
                Console.Error.WriteLine($"[RemoteDesktop] Opened in {_timeProvider.GetElapsedTime(began).TotalMilliseconds:0} ms.");
            }
            catch
            {
                // Whatever the steps before the failing one opened.
                session.Streams?.Close(string.Empty);
                CloseConnection(session);
                throw;
            }
        }

        /// <summary>
        /// Ends the open session, as stopping it from the desktop's top bar or tray would, without
        /// calling the onEnded OpenAsync was given. False when none is open.
        /// </summary>
        public bool Close()
        {
            Session? session;
            lock (_lock)
            {
                session = _session;
                if (session == null)
                    return false;

                session.IsEnded = true;
                _session = null;
                _whyNotOpen = OFF;
            }

            Console.Error.WriteLine("[RemoteDesktop] Closed by StepinFlow.");
            session.Streams?.Close(WhyNotOpen());
            CloseConnection(session);
            return true;
        }

        /// <summary>
        /// What every screenshot and press throws from now on, until the next opening: for once it is
        /// known why the desktop ended the session, as the desktop does not say.
        /// </summary>
        public void SetWhyNotOpen(string why)
        {
            lock (_lock)
                _whyNotOpen = why;
        }


        // ================================================================
        // Public methods: the session, for the screen and input adapters
        // ================================================================

        /// <summary>The open session's streams. Throws why there are none while no session is open.</summary>
        public ScreenCastStreams Streams()
        {
            return Opened().Streams!;
        }

        /// <summary>
        /// Keeps the streams awake, at the listening rate, until the matching stop, so their cursor
        /// metadata is current for the presses the hook hears. Counted, and holds for streams a later
        /// session opens.
        /// </summary>
        public void StartFollowingPointer()
        {
            Interlocked.Increment(ref _pointerFollowers);

            ScreenCastStreams? streams;
            lock (_lock)
                streams = _session?.Streams;

            streams?.Follow();
        }

        public void StopFollowingPointer()
        {
            Interlocked.Decrement(ref _pointerFollowers);
        }

        /// <summary>
        /// Moves the pointer to a point on a monitor's stream, exactly as given: GNOME reads it in
        /// the stream's pixels and KDE in its logical units, so MouseService picks.
        /// </summary>
        public void MovePointer(SharedMonitor monitor, PointF onStream)
        {
            Session session = Opened();
            Queued(session, () => DBusRemoteDesktop.MovePointerAsync(session.Connection, session.Handle, monitor.NodeId, onStream));
        }

        /// <summary>Presses or lets go of a mouse button, by its evdev code.</summary>
        public void PressButton(int button, bool isDown)
        {
            Session session = Opened();
            Queued(session, () => DBusRemoteDesktop.PressButtonAsync(session.Connection, session.Handle, button, isDown));
        }

        /// <summary>Turns the wheel whole steps: positive is down or right.</summary>
        public void Scroll(bool isHorizontal, int steps)
        {
            Session session = Opened();
            Queued(session, () => DBusRemoteDesktop.ScrollAsync(session.Connection, session.Handle, isHorizontal, steps));
        }

        /// <summary>Presses or lets go of a key by its evdev code, the key's place whatever the layout.</summary>
        public void PressKey(int keycode, bool isDown)
        {
            Session session = Opened();
            Queued(session, () => DBusRemoteDesktop.PressKeyAsync(session.Connection, session.Handle, keycode, isDown));
        }

        /// <summary>Presses or lets go of whatever key types a keysym on the active layout.</summary>
        public void PressKeysym(int keysym, bool isDown)
        {
            Session session = Opened();
            Queued(session, () => DBusRemoteDesktop.PressKeysymAsync(session.Connection, session.Handle, keysym, isDown));
        }

        /// <summary>
        /// Returns once the desktop has answered every press sent before, as a keysym is looked up on the
        /// layout active as the desktop takes it. Throws why not when the session ends first.
        /// </summary>
        public void WaitForPresses()
        {
            Session session = Opened();
            BlockingCollection<bool> answered = new BlockingCollection<bool>();
            Queued(session, () =>
            {
                answered.Add(true);
                return Task.CompletedTask;
            });

            // Each press ahead is answered within ANSWER_WAIT_MS, or ends the session.
            while (!answered.TryTake(out _, ENDED_CHECK_MS))
            {
                bool isOpen;
                lock (_lock)
                    isOpen = _session == session;

                if (!isOpen)
                    throw new InvalidOperationException(WhyNotOpen());
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Connects as StepinFlow, checks the desktop can grant access, and creates an empty session,
        // watched from now on for the desktop closing it.
        private async Task ConnectAsync(Session session, CancellationToken ct)
        {
            DBusConnection connection = session.Connection;

            // Say which app is asking, before any other call, so the permission is for StepinFlow.
            await connection.ConnectAsync();
            await DBusDesktop.RegisterAsync(connection);

            // Both interfaces must be there; a version of 0 means the desktop has no backend for one.
            uint remoteDesktopVersion = await DBusDesktop.ReadUInt32PropertyAsync(connection, DBusRemoteDesktop.DBUS_INTERFACE, "version");
            uint screenCastVersion = await DBusDesktop.ReadUInt32PropertyAsync(connection, DBusScreenCast.DBUS_INTERFACE, "version");
            if (remoteDesktopVersion == 0 || screenCastVersion == 0)
                throw new InvalidOperationException("This desktop cannot grant access to the screen and input: its xdg-desktop-portal service is missing.");

            session.Handle = await DBusRemoteDesktop.CreateSessionAsync(connection, ct);
            session.ClosedWatch = await DBusSession.WatchClosedAsync(connection, session.Handle, (string reason) => Ended(session, reason));

            Console.Error.WriteLine($"[RemoteDesktop] Connected: RemoteDesktop {remoteDesktopVersion}, ScreenCast {screenCastVersion}.");
        }

        // Asks for the keyboard, the mouse and every monitor. The desktop's dialog shows here, unless
        // the restore token from last time stands in for it. Returns the monitors the person shared.
        private async Task<List<ScreenCastStream>> AskAsync(Session session, CancellationToken ct)
        {
            DBusConnection connection = session.Connection;

            // Metadata keeps the pointer off the screenshots, as on Windows, and says where it is.
            uint cursorModes = await DBusDesktop.ReadUInt32PropertyAsync(connection, DBusScreenCast.DBUS_INTERFACE, "AvailableCursorModes");
            uint cursorMode = DBusScreenCast.CURSOR_HIDDEN;
            if ((cursorModes & DBusScreenCast.CURSOR_METADATA) != 0)
                cursorMode = DBusScreenCast.CURSOR_METADATA;

            // What to ask for: the keyboard and the mouse, kept until the person revokes them, and every monitor they pick.
            // The restore token from last time asks for the same answer again.
            string restoreToken = DesktopPermissionToken.Read();
            await DBusRemoteDesktop.SelectDevicesAsync(connection, session.Handle, restoreToken, ct);
            await DBusScreenCast.SelectSourcesAsync(connection, session.Handle, cursorMode, ct);

            // The question itself. The answer says what the person allowed, and holds a new token for next time.
            long askedAt = _timeProvider.GetTimestamp();
            Dictionary<string, VariantValue> started;
            try
            {
                started = await DBusRemoteDesktop.StartAsync(connection, session.Handle, ct);
            }
            catch
            {
                // A token works once, and Start has used it whatever the answer: the file keeps
                // only one that can still stand in for the dialog.
                if (restoreToken.Length > 0)
                    DesktopPermissionToken.Save(string.Empty);

                throw;
            }

            string newRestoreToken = DBusReplies.ReadText(started, "restore_token");
            uint devices = DBusReplies.ReadUInt32(started, "devices");

            Console.Error.WriteLine($"[RemoteDesktop] Start answered in {_timeProvider.GetElapsedTime(askedAt).TotalMilliseconds:0} ms, the dialog included if it showed. "
                + $"Restore token used: {restoreToken.Length > 0}, a new one given: {newRestoreToken.Length > 0}. Devices {devices}, cursor mode {cursorMode}.");

            // Refused without both, as no flow could click or type, and not kept, as it would come
            // back at every start without the dialog that can change it.
            string missing = LinuxDesktop.MissingInputReason(
                (devices & DBusRemoteDesktop.DEVICE_KEYBOARD) != 0,
                (devices & DBusRemoteDesktop.DEVICE_POINTER) != 0,
                LinuxDesktop.IsGnome());
            if (missing.Length > 0)
            {
                DesktopPermissionToken.Save(string.Empty);
                throw new InvalidOperationException(missing);
            }

            DesktopPermissionToken.Save(newRestoreToken);
            return DBusReplies.ReadStreams(started);
        }

        // Starts receiving the monitors' images, through the PipeWire connection the desktop hands over.
        private async Task OpenStreamsAsync(Session session, List<ScreenCastStream> streams, CancellationToken ct)
        {
            using (SafeFileHandle pipeWire = await DBusScreenCast.OpenPipeWireRemoteAsync(session.Connection, session.Handle))
                session.Streams = await ScreenCastStreams.OpenAsync(pipeWire, streams, (string reason) => Ended(session, reason), IsPointerFollowed, _timeProvider, ct);
        }

        // Whether anything follows the pointer; the streams ask.
        private bool IsPointerFollowed()
        {
            return Volatile.Read(ref _pointerFollowers) > 0;
        }

        // The desktop closed the session, or its connection or a stream failed.
        private void Ended(Session session, string reason)
        {
            lock (_lock)
            {
                if (session.IsEnded)
                    return;

                session.IsEnded = true;
                session.EndedReason = reason;

                // Still opening: OpenAsync finds out.
                if (_session != session)
                    return;

                _session = null;
                _whyNotOpen = reason + UNTIL_ALLOWED;
            }

            Console.Error.WriteLine("[RemoteDesktop] The session ended: " + reason);
            session.Streams?.Close(WhyNotOpen());

            // Not on the D-Bus thread the Closed signal came on, as closing ends that connection.
            _ = Task.Run(() => CloseConnection(session));
            session.OnEnded(reason);
        }

        // The open session, or why there is none.
        private Session Opened()
        {
            lock (_lock)
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);
                if (_session != null)
                    return _session;
            }

            throw new InvalidOperationException(WhyNotOpen());
        }

        // A session that ended takes no more presses.
        private void Queued(Session session, Func<Task> press)
        {
            if (!session.Presses.Writer.TryWrite(press))
                throw new InvalidOperationException(WhyNotOpen());
        }

        // One press at a time: the portal takes each call on a thread of its own, so a press sent
        // before the one ahead is answered can overtake it. It answers once it has passed a press on.
        private async Task SendPressesAsync(Session session)
        {
            await foreach (Func<Task> press in session.Presses.Reader.ReadAllAsync())
            {
                try
                {
                    await press().WaitAsync(TimeSpan.FromMilliseconds(ANSWER_WAIT_MS), _timeProvider);
                }
                catch (DBusErrorReplyException ex)
                {
                    Console.Error.WriteLine("[RemoteDesktop] The desktop refused a press: " + ex.ErrorMessage);
                }
                catch (TimeoutException)
                {
                    Ended(session, "The desktop stopped answering StepinFlow's presses.");
                    return;
                }
                catch (Exception ex)
                {
                    // The connection closed or broke. Ended does nothing for a session already over.
                    Console.Error.WriteLine("[RemoteDesktop] A press failed: " + ex.Message);
                    Ended(session, "The connection to the desktop closed.");
                    return;
                }
            }
        }

        // What a screenshot or a press says while no session is open.
        private string WhyNotOpen()
        {
            if (_unsupportedReason.Length > 0)
                return _unsupportedReason;

            lock (_lock)
                return _whyNotOpen;
        }

        // Stops taking presses and watching for Closed, tells the desktop the session is over, and
        // drops the connection.
        private static void CloseConnection(Session session)
        {
            session.Presses.Writer.TryComplete();
            session.ClosedWatch?.Dispose();
            if (session.Handle.Length > 0)
                DBusSession.Close(session.Connection, session.Handle);

            session.Connection.Dispose();
        }


        // ================================================================
        // Dispose
        // ================================================================

        public void Dispose()
        {
            Session? session;
            lock (_lock)
            {
                if (_isDisposed)
                    return;

                _isDisposed = true;
                session = _session;
                _session = null;
            }

            _disposing.Cancel();
            if (session == null)
                return;

            session.Streams?.Close("StepinFlow is closing.");
            CloseConnection(session);
        }


        // ================================================================
        // Private types
        // ================================================================

        // A session's D-Bus side, its streams and presses, and who hears when it ends.
        private sealed class Session
        {
            public required DBusConnection Connection { get; init; }
            public required Action<string> OnEnded { get; init; }
            public string Handle { get; set; } = string.Empty;
            public ScreenCastStreams? Streams { get; set; }
            public IDisposable? ClosedWatch { get; set; }
            public bool IsEnded { get; set; }
            public string EndedReason { get; set; } = string.Empty;

            // Waiting to go, in the order they were made.
            public Channel<Func<Task>> Presses { get; } = Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions { SingleReader = true });
        }
    }
}
