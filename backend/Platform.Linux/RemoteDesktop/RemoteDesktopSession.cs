using Microsoft.Win32.SafeHandles;
using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.Screen;
using Tmds.DBus.Protocol;

namespace Platform.Linux.RemoteDesktop
{
    /// <summary>
    /// The one RemoteDesktop session that screenshots and presses share, with ScreenCast monitors, so one permission dialog covers both. 
    /// </summary>
    internal sealed class RemoteDesktopSession : IDisposable
    {
        private const string UNTIL_ALLOWED = " StepinFlow cannot see the screen or press keys until it is allowed on Home.";
        private const string OFF = "Desktop control is off." + UNTIL_ALLOWED;

        private readonly DesktopPermissionToken _permissionToken;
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

        public RemoteDesktopSession(DesktopPermissionToken permissionToken, TimeProvider timeProvider)
        {
            _permissionToken = permissionToken;
            _timeProvider = timeProvider;
            _unsupportedReason = DesktopEnvironment.UnsupportedReason();
        }


        // ================================================================
        // Public methods: opening the session
        // ================================================================

        /// <summary>Why this desktop gives StepinFlow no session, in a sentence for the person; empty when it does.</summary>
        public string UnsupportedReason()
        {
            return _unsupportedReason;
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
                session.Presses = new PressQueue(session.Connection, session.Handle, _timeProvider);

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

                _ = session.Presses.SendAsync((string reason) => Ended(session, reason));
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
            session.Presses?.Close(WhyNotOpen());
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

        /// <summary>The open session's presses. Throws why there are none while no session is open.</summary>
        public PressQueue Presses()
        {
            return Opened().Presses!;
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
            string restoreToken = _permissionToken.Read();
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
                    _permissionToken.Save(string.Empty);

                throw;
            }

            string newRestoreToken = DBusReplies.ReadText(started, "restore_token");
            uint devices = DBusReplies.ReadUInt32(started, "devices");

            Console.Error.WriteLine($"[RemoteDesktop] Start answered in {_timeProvider.GetElapsedTime(askedAt).TotalMilliseconds:0} ms, the dialog included if it showed. "
                + $"Restore token used: {restoreToken.Length > 0}, a new one given: {newRestoreToken.Length > 0}. Devices {devices}, cursor mode {cursorMode}.");

            // Refused without both, as no flow could click or type, and not kept, as it would come
            // back at every start without the dialog that can change it.
            string missing = DesktopEnvironment.MissingInputReason(
                (devices & DBusRemoteDesktop.DEVICE_KEYBOARD) != 0,
                (devices & DBusRemoteDesktop.DEVICE_POINTER) != 0,
                DesktopEnvironment.IsGnome());
            if (missing.Length > 0)
            {
                _permissionToken.Save(string.Empty);
                throw new InvalidOperationException(missing);
            }

            _permissionToken.Save(newRestoreToken);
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
            session.Presses?.Close(WhyNotOpen());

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

        // What a screenshot or a press says while no session is open.
        private string WhyNotOpen()
        {
            if (_unsupportedReason.Length > 0)
                return _unsupportedReason;

            lock (_lock)
                return _whyNotOpen;
        }

        // Stops watching for Closed, tells the desktop the session is over, and drops the connection.
        private static void CloseConnection(Session session)
        {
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
            session.Presses?.Close("StepinFlow is closing.");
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
            public PressQueue? Presses { get; set; }
            public IDisposable? ClosedWatch { get; set; }
            public bool IsEnded { get; set; }
            public string EndedReason { get; set; } = string.Empty;
        }
    }
}
