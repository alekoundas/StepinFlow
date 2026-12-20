using Core.Enums;
using Core.Models.Dtos;
using Platform.Linux.DBus;
using Platform.Linux.RemoteDesktop;
using Tmds.DBus.Protocol;

namespace Platform.Linux.SystemPermission.BrowserTab
{
    /// <summary>
    /// Browser tabs: the desktop's switch for accessibility, which a browser's tabs are read through.
    /// Programs describe themselves only while it is on, and look at it as they start. Windows needs
    /// nothing like it. StepinFlow turns it on itself, the first time a flow reads a tab, so nothing is
    /// asked for: the card only shows where it stands, and follows it as anyone turns it.
    /// </summary>
    public sealed class BrowserTabPermission : IDisposable
    {
        private const string TURNED_ON = "Turned on while StepinFlow was open: a browser that was open before shows its tabs once it is started again.";
        private const string NO_BUS = "This session has no D-Bus session bus, which the desktop's accessibility is asked over.";

        private readonly Action _onChanged;

        // Null in a session without a bus, where it is not available.
        private readonly DBusConnection? _connection;

        // Guards the state and its message.
        private readonly Lock _lock = new Lock();
        private PermissionStateEnum _state = PermissionStateEnum.NOT_GRANTED;
        private string _message = string.Empty;

        /// <summary>onChanged is called after every change, on the thread that made it, and must return at once.</summary>
        public BrowserTabPermission(Action onChanged) : this(DBusAddress.Session, LinuxDesktop.UnsupportedReason(), onChanged)
        {
        }

        /// <summary>For a test, which brings a bus of its own with the desktop's accessibility on it.</summary>
        public BrowserTabPermission(string? sessionBus, string unsupportedReason, Action onChanged)
        {
            _onChanged = onChanged;

            if (!string.IsNullOrEmpty(sessionBus))
                _connection = new DBusConnection(new DBusConnectionOptions(sessionBus) { AutoConnect = true });

            if (unsupportedReason.Length == 0 && _connection == null)
                unsupportedReason = NO_BUS;

            if (unsupportedReason.Length > 0)
            {
                _state = PermissionStateEnum.UNSUPPORTED;
                _message = unsupportedReason;
            }
        }


        // ================================================================
        // Public methods
        // ================================================================

        public PermissionStatusDto GetStatus()
        {
            lock (_lock)
                return new PermissionStatusDto { State = _state, Message = _message };
        }

        /// <summary>Asks for nothing: looks at the switch, and from then on follows it.</summary>
        public void StartAtLaunch()
        {
            if (_connection == null || GetStatus().State == PermissionStateEnum.UNSUPPORTED)
                return;

            _ = StartAtLaunchAsync(_connection);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Watched before it is looked at, so a turn in between is not missed. Never throws.
        private async Task StartAtLaunchAsync(DBusConnection connection)
        {
            try
            {
                await DBusAccessibility.WatchSwitchAsync(connection, SayTurned);

                PermissionStateEnum state = PermissionStateEnum.NOT_GRANTED;
                if (await DBusAccessibility.IsOnAsync(connection))
                    state = PermissionStateEnum.GRANTED;

                // A turn heard in between said more.
                if (GetStatus().State != state)
                    Say(state, string.Empty);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[BrowserTabPermission] The desktop's accessibility could not be asked: " + ex.Message);
                Say(PermissionStateEnum.UNSUPPORTED, "The desktop's accessibility could not be asked: " + ex.Message);
            }
        }

        // While StepinFlow is open: a browser that started before it was turned on needs starting again.
        private void SayTurned(bool isOn)
        {
            if (isOn)
                Say(PermissionStateEnum.GRANTED, TURNED_ON);
            else
                Say(PermissionStateEnum.NOT_GRANTED, string.Empty);
        }

        private void Say(PermissionStateEnum state, string message)
        {
            lock (_lock)
            {
                if (_state == state && _message == message)
                    return;

                _state = state;
                _message = message;
            }

            _onChanged();
        }


        // ================================================================
        // Dispose
        // ================================================================

        // Ends the watch too.
        public void Dispose()
        {
            _connection?.Dispose();
        }
    }
}
