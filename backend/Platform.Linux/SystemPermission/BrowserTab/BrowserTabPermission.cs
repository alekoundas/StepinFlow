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
    /// nothing like it. Launch turns it on where it is off, Request turns it on and Stop off, for every
    /// program, and the desktop keeps it as it was left. The card follows it as anyone turns it.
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

        // One turn or look at a time, so the last one to end saw where it is.
        private readonly SemaphoreSlim _turn = new SemaphoreSlim(1, 1);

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

        /// <summary>Turns it on where it is off, and from then on follows it.</summary>
        public void StartAtLaunch()
        {
            if (_connection == null || GetStatus().State == PermissionStateEnum.UNSUPPORTED)
                return;

            _ = StartAtLaunchAsync(_connection);
        }

        /// <summary>WAITING until it is on. False when it is on, being turned, or not available here.</summary>
        public bool Request()
        {
            lock (_lock)
            {
                if (_state != PermissionStateEnum.NOT_GRANTED || _connection == null)
                    return false;

                _state = PermissionStateEnum.WAITING;
                _message = string.Empty;
            }

            _onChanged();
            _ = TurnAsync(_connection, isOn: true);
            return true;
        }

        /// <summary>WAITING until it is off, for every program. False when it is not on.</summary>
        public bool Stop()
        {
            lock (_lock)
            {
                if (_state != PermissionStateEnum.GRANTED || _connection == null)
                    return false;

                _state = PermissionStateEnum.WAITING;
                _message = string.Empty;
            }

            _onChanged();
            _ = TurnAsync(_connection, isOn: false);
            return true;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Watched before it is looked at, so a turn in between is not missed. Never throws.
        private async Task StartAtLaunchAsync(DBusConnection connection)
        {
            await _turn.WaitAsync();
            try
            {
                await DBusAccessibility.WatchSwitchAsync(connection, SayTurned);

                PermissionStatusDto status = new PermissionStatusDto { State = PermissionStateEnum.GRANTED };
                if (!await DBusAccessibility.IsOnAsync(connection))
                    status = await TurnedAsync(connection, isOn: true);

                // While it waits, a request or a stop is next in turn, and says how that went.
                if (GetStatus().State != PermissionStateEnum.WAITING)
                    Say(status.State, status.Message);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[BrowserTabPermission] The desktop's accessibility could not be asked: " + ex.Message);
                Say(PermissionStateEnum.UNSUPPORTED, "The desktop's accessibility could not be asked: " + ex.Message);
            }
            finally
            {
                _turn.Release();
            }
        }

        // For a request or a stop. Never throws.
        private async Task TurnAsync(DBusConnection connection, bool isOn)
        {
            await _turn.WaitAsync();
            try
            {
                PermissionStatusDto status = await TurnedAsync(connection, isOn);
                Say(status.State, status.Message);
            }
            finally
            {
                _turn.Release();
            }
        }

        // Turns it, then reads where that left it: turned on, a browser from before needs starting
        // again, and a turn that failed says why. Never throws.
        private static async Task<PermissionStatusDto> TurnedAsync(DBusConnection connection, bool isOn)
        {
            string failure = string.Empty;
            try
            {
                await DBusAccessibility.TurnAsync(connection, isOn);
            }
            catch (Exception ex)
            {
                string turn = "off";
                if (isOn)
                    turn = "on";

                failure = "The desktop's accessibility could not be turned " + turn + ": " + ex.Message;
                Console.Error.WriteLine("[BrowserTabPermission] " + failure);
            }

            try
            {
                if (!await DBusAccessibility.IsOnAsync(connection))
                    return new PermissionStatusDto { State = PermissionStateEnum.NOT_GRANTED, Message = failure };

                string message = failure;
                if (message.Length == 0 && isOn)
                    message = TURNED_ON;

                return new PermissionStatusDto { State = PermissionStateEnum.GRANTED, Message = message };
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[BrowserTabPermission] The desktop's accessibility could not be asked: " + ex.Message);
                return new PermissionStatusDto { State = PermissionStateEnum.NOT_GRANTED, Message = "The desktop's accessibility could not be asked: " + ex.Message };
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
