using Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace Platform.Linux.SystemPermission.Desktop
{
    /// <summary>
    /// Whether the person is at their screen, asked of logind: not while it is locked or has gone
    /// idle, nor while another account has it.
    /// </summary>
    public sealed class PersonPresence
    {
        private const int LEAVING_WAIT_MS = 2000; // GNOME says the screen is locked a moment after it ended the session for it.
        private const int LEAVING_POLL_MS = 100;
        private const int RETURN_POLL_MS = 1000;

        private readonly TimeProvider _timeProvider;
        private readonly string? _systemBus;

        public PersonPresence(TimeProvider timeProvider) : this(timeProvider, DBusAddress.System)
        {
        }

        /// <summary>For a test, which brings a bus of its own.</summary>
        public PersonPresence(TimeProvider timeProvider, string? systemBus)
        {
            _timeProvider = timeProvider;
            _systemBus = systemBus;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Whether they are away, or turn out to be within two seconds.</summary>
        public async Task<bool> HasLeftAsync(CancellationToken ct)
        {
            using DBusConnection connection = await ConnectAsync();
            long began = _timeProvider.GetTimestamp();

            while (!await DBusLogind.IsPersonAwayAsync(connection))
            {
                if (_timeProvider.GetElapsedTime(began).TotalMilliseconds >= LEAVING_WAIT_MS)
                    return false;

                await Task.Delay(TimeSpan.FromMilliseconds(LEAVING_POLL_MS), _timeProvider, ct);
            }

            return true;
        }

        /// <summary>Done once they are back, at the latest a second after.</summary>
        public async Task WaitForReturnAsync(CancellationToken ct)
        {
            using DBusConnection connection = await ConnectAsync();

            while (await DBusLogind.IsPersonAwayAsync(connection))
                await Task.Delay(TimeSpan.FromMilliseconds(RETURN_POLL_MS), _timeProvider, ct);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<DBusConnection> ConnectAsync()
        {
            if (string.IsNullOrEmpty(_systemBus))
                throw new InvalidOperationException("This system has no D-Bus system bus, which logind is on.");

            DBusConnection connection = new DBusConnection(_systemBus);
            await connection.ConnectAsync();
            return connection;
        }
    }
}
