using Platform.Linux.DBus;
using Platform.Linux.Models;
using System.Collections.Concurrent;
using System.Drawing;
using System.Threading.Channels;
using Tmds.DBus.Protocol;

namespace Platform.Linux.RemoteDesktop
{
    /// <summary>
    /// An open session's presses: the pointer's moves, the buttons, the wheel and the keys, which go to
    /// the desktop one at a time in the order they were made.
    /// </summary>
    internal sealed class PressQueue
    {
        private const int ANSWER_WAIT_MS = 5000; // The portal answers a press in a millisecond or so; one with no answer by then is stuck.
        private const int CLOSED_CHECK_MS = 100; // How often a wait for the answers looks whether the queue has closed

        private readonly DBusConnection _connection;
        private readonly string _sessionHandle;
        private readonly TimeProvider _timeProvider;
        private readonly Channel<Func<Task>> _presses = Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions { SingleReader = true });

        // Null while it is open.
        private volatile string? _whyClosed;

        public PressQueue(DBusConnection connection, string sessionHandle, TimeProvider timeProvider)
        {
            _connection = connection;
            _sessionHandle = sessionHandle;
            _timeProvider = timeProvider;
        }


        // ================================================================
        // Public methods: the presses, which throw why once it is closed
        // ================================================================

        /// <summary>
        /// Moves the pointer to a point on a monitor's stream, exactly as given: GNOME reads it in
        /// the stream's pixels and KDE in its logical units, so MousePlatform picks.
        /// </summary>
        public void MovePointer(SharedMonitor monitor, PointF onStream)
        {
            Add(() => DBusRemoteDesktop.MovePointerAsync(_connection, _sessionHandle, monitor.NodeId, onStream));
        }

        /// <summary>Presses or lets go of a mouse button, by its evdev code.</summary>
        public void PressButton(int button, bool isDown)
        {
            Add(() => DBusRemoteDesktop.PressButtonAsync(_connection, _sessionHandle, button, isDown));
        }

        /// <summary>Turns the wheel whole steps: positive is down or right.</summary>
        public void Scroll(bool isHorizontal, int steps)
        {
            Add(() => DBusRemoteDesktop.ScrollAsync(_connection, _sessionHandle, isHorizontal, steps));
        }

        /// <summary>Presses or lets go of a key by its evdev code, the key's place whatever the layout.</summary>
        public void PressKey(int keycode, bool isDown)
        {
            Add(() => DBusRemoteDesktop.PressKeyAsync(_connection, _sessionHandle, keycode, isDown));
        }

        /// <summary>Presses or lets go of whatever key types a keysym on the active layout.</summary>
        public void PressKeysym(int keysym, bool isDown)
        {
            Add(() => DBusRemoteDesktop.PressKeysymAsync(_connection, _sessionHandle, keysym, isDown));
        }

        /// <summary>
        /// Returns once the desktop has answered every press made before, for a pause to start from the
        /// last of them. Throws why not when the queue closes first.
        /// </summary>
        public void WaitForAnswers()
        {
            BlockingCollection<bool> answered = new BlockingCollection<bool>();
            Add(() =>
            {
                answered.Add(true);
                return Task.CompletedTask;
            });

            while (!answered.TryTake(out _, CLOSED_CHECK_MS))
            {
                if (_whyClosed != null)
                    throw new InvalidOperationException(_whyClosed);
            }
        }


        // ================================================================
        // Public methods: for the session
        // ================================================================

        /// <summary>
        /// Sends the presses as they come, until the queue closes. Never throws: onFailed hears why the
        /// desktop takes no more.
        /// </summary>
        public async Task SendAsync(Action<string> onFailed)
        {
            // The portal takes each call on a thread of its own, so a press sent before the one ahead is
            // answered can overtake it. It answers once it has passed a press on.
            await foreach (Func<Task> press in _presses.Reader.ReadAllAsync())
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
                    onFailed("The desktop stopped answering StepinFlow's presses.");
                    return;
                }
                catch (Exception ex)
                {
                    // The connection closed or broke, which the session may know already.
                    Console.Error.WriteLine("[RemoteDesktop] A press failed: " + ex.Message);
                    onFailed("The connection to the desktop closed.");
                    return;
                }
            }
        }

        /// <summary>Takes no more presses, and ends a wait for the answers.</summary>
        public void Close(string why)
        {
            _whyClosed = why;
            _presses.Writer.TryComplete();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Add(Func<Task> press)
        {
            if (!_presses.Writer.TryWrite(press))
                throw new InvalidOperationException(_whyClosed);
        }
    }
}
