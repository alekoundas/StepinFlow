using Core.Enums;
using Core.Models.Dtos;
using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;
using Tmds.DBus.Protocol;

namespace Platform.Linux.SystemPermission.Window
{
    /// <summary>
    /// Window control: StepinFlow may find, focus, move, resize and close other programs' windows, and
    /// switch keyboard layouts as it types. Only GNOME needs it. Its window manager, GNOME Shell, takes
    /// no script from a program, as KDE's does, but it loads extensions, so a small one of StepinFlow's
    /// own does the work inside it.
    ///
    /// Request puts the extension in the person's own account, with no password, and Stop removes it.
    /// GNOME Shell looks for new extensions only as it starts, so the first time takes a sign-out.
    /// Granted while the extension is turned on. Only a step that uses a window needs it, or text that
    /// takes a switch of keyboard layout, or that the person's layouts type differently where they
    /// added more than one, so launch does not ask for it.
    /// </summary>
    public sealed class WindowPermission : IDisposable
    {
        private const string SIGN_OUT = "The extension is in place. GNOME loads it as you sign in, so sign out and in again, from the power button in the menu at the top right, then start StepinFlow.";
        private const string NEWER_IN_PLACE = "A newer version of the extension is in place. GNOME uses it once you sign out and in again.";
        private const string TURNED_OFF = "The extension is turned off in GNOME. Request turns it on.";

        // GNOME does so itself when it crashes just after a sign-in, and Ubuntu comes without its Extensions app.
        private const string ALL_TURNED_OFF = "GNOME has every extension turned off. Its Extensions app turns them on, and so does this command in a terminal: gsettings set org.gnome.shell disable-user-extensions false";

        private const string NO_BUS = "This session has no D-Bus session bus, which GNOME Shell is asked over.";

        // GNOME Shell answers first, then turns the extension on, then loads it.
        private const int TURNED_ON_WITHIN_MS = 5_000;
        private const int TURNED_ON_POLL_MS = 50;

        private readonly GnomeExtensionFiles _files;
        private readonly TimeProvider _timeProvider;
        private readonly Action _onChanged;

        // Null in a session without a bus, where the permission is not available.
        private readonly DBusConnection? _connection;

        // Guards the state and its message.
        private readonly Lock _lock = new Lock();
        private PermissionStateEnum _state = PermissionStateEnum.NOT_GRANTED;
        private string _message = string.Empty;

        // One change or look at a time, so the last one to end saw how things are.
        private readonly SemaphoreSlim _turn = new SemaphoreSlim(1, 1);

        // Set once this launch put a newer extension in place of the one GNOME has loaded.
        private bool _isNewerInPlace;

        /// <summary>onChanged is called after every change, on the thread that made it, and must return at once.</summary>
        public WindowPermission(TimeProvider timeProvider, Action onChanged)
            : this(DBusAddress.Session, LinuxDesktop.UnsupportedReason(), new GnomeExtensionFiles(), timeProvider, onChanged)
        {
        }

        /// <summary>For a test, which brings a bus of its own, GNOME Shell on it, and a folder for the extension.</summary>
        public WindowPermission(string? sessionBus, string unsupportedReason, GnomeExtensionFiles files, TimeProvider timeProvider, Action onChanged)
        {
            _files = files;
            _timeProvider = timeProvider;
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

        /// <summary>
        /// Asks for nothing. Turns on an extension installed before the person signed in, puts a newer one
        /// in the place of an older, and from then on follows what the person does with it in GNOME.
        /// </summary>
        public void StartAtLaunch()
        {
            if (_connection == null || GetStatus().State == PermissionStateEnum.UNSUPPORTED)
                return;

            _ = StartAtLaunchAsync(_connection);
        }

        /// <summary>WAITING until it is in place. False when it is, or is not available here.</summary>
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
            _ = ChangeAsync(_connection, isAskedFor: true, () => InstallOrTurnOnAsync(_connection));
            return true;
        }

        /// <summary>WAITING until it is removed. False when there is none in place.</summary>
        public bool Stop()
        {
            lock (_lock)
            {
                if ((_state != PermissionStateEnum.GRANTED && _state != PermissionStateEnum.SIGN_OUT_NEEDED) || _connection == null)
                    return false;

                _state = PermissionStateEnum.WAITING;
                _message = string.Empty;
            }

            _onChanged();
            _ = ChangeAsync(_connection, isAskedFor: true, () => RemoveAsync(_connection));
            return true;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Never throws.
        private async Task StartAtLaunchAsync(DBusConnection connection)
        {
            await ChangeAsync(connection, isAskedFor: false, async () =>
            {
                // The person can turn it on and off and remove it in GNOME too: then a look is enough.
                await DBusGnomeShell.WatchExtensionsAsync(connection, (string uuid) =>
                {
                    if (uuid == GnomeExtensionFiles.UUID)
                        _ = ChangeAsync(connection, isAskedFor: false, () => Task.CompletedTask);
                });

                if (!_files.AreInstalled())
                    return;

                _isNewerInPlace = _files.Update();

                if (_files.AreToBeTurnedOn() && await DBusGnomeShell.GetExtensionAsync(connection, GnomeExtensionFiles.UUID) != null)
                {
                    await TurnOnAsync(connection);
                    _files.SayTurnedOn();
                }
            });
        }

        // One that GNOME Shell knows needs no sign-out.
        private async Task InstallOrTurnOnAsync(DBusConnection connection)
        {
            if (await DBusGnomeShell.GetExtensionAsync(connection, GnomeExtensionFiles.UUID) == null)
                _files.Install();
            else
                await TurnOnAsync(connection);
        }

        private async Task TurnOnAsync(DBusConnection connection)
        {
            await DBusGnomeShell.EnableExtensionAsync(connection, GnomeExtensionFiles.UUID);

            long began = _timeProvider.GetTimestamp();
            while (_timeProvider.GetElapsedTime(began).TotalMilliseconds < TURNED_ON_WITHIN_MS && await DBusGnomeShell.AreExtensionsOnAsync(connection))
            {
                GnomeExtensionInfo? extension = await DBusGnomeShell.GetExtensionAsync(connection, GnomeExtensionFiles.UUID);
                if (extension == null || extension.IsActive || extension.IsOutOfDate || extension.Error.Length > 0)
                    return;

                await Task.Delay(TimeSpan.FromMilliseconds(TURNED_ON_POLL_MS), _timeProvider);
            }
        }

        // GNOME Shell unloads one it knows and deletes its folder. It leaves alone one it does not know yet.
        private async Task RemoveAsync(DBusConnection connection)
        {
            await DBusGnomeShell.UninstallExtensionAsync(connection, GnomeExtensionFiles.UUID);
            _files.Remove();
        }

        // Makes the change, then says where that left it, and why the change failed if it did. Never throws.
        private async Task ChangeAsync(DBusConnection connection, bool isAskedFor, Func<Task> change)
        {
            await _turn.WaitAsync();
            try
            {
                string failure = string.Empty;
                try
                {
                    await change();
                }
                catch (Exception ex)
                {
                    failure = ex.Message;
                    Console.Error.WriteLine("[WindowPermission] GNOME's extension could not be changed: " + ex.Message);
                }

                PermissionStatusDto status = await ReadAsync(connection);
                if (failure.Length > 0)
                    status.Message = failure;

                // While it waits, a request or a stop is next in turn, and says how that went.
                if (isAskedFor || GetStatus().State != PermissionStateEnum.WAITING)
                    Say(status);
            }
            finally
            {
                _turn.Release();
            }
        }

        // Where it stands, by GNOME Shell and the files. Never throws.
        private async Task<PermissionStatusDto> ReadAsync(DBusConnection connection)
        {
            try
            {
                string version = await DBusGnomeShell.GetVersionAsync(connection);
                if (!GnomeExtensionFiles.Supports(version))
                    return new PermissionStatusDto { State = PermissionStateEnum.UNSUPPORTED, Message = $"This version of StepinFlow does not know GNOME {version}. A newer one may." };

                GnomeExtensionInfo? extension = await DBusGnomeShell.GetExtensionAsync(connection, GnomeExtensionFiles.UUID);
                if (extension == null && !_files.AreInstalled())
                    return new PermissionStatusDto { State = PermissionStateEnum.NOT_GRANTED };

                if (extension == null)
                    return new PermissionStatusDto { State = PermissionStateEnum.SIGN_OUT_NEEDED, Message = SIGN_OUT };

                // Loaded before StepinFlow put one in place that names this GNOME.
                if (extension.IsOutOfDate)
                    return new PermissionStatusDto { State = PermissionStateEnum.SIGN_OUT_NEEDED, Message = NEWER_IN_PLACE };

                if (!await DBusGnomeShell.AreExtensionsOnAsync(connection))
                    return new PermissionStatusDto { State = PermissionStateEnum.NOT_GRANTED, Message = ALL_TURNED_OFF };

                if (!extension.IsEnabled)
                    return new PermissionStatusDto { State = PermissionStateEnum.NOT_GRANTED, Message = TURNED_OFF };

                if (extension.Error.Length > 0)
                    return new PermissionStatusDto { State = PermissionStateEnum.NOT_GRANTED, Message = "GNOME could not load the extension: " + extension.Error + ". Signing out and in loads it again." };

                string message = string.Empty;
                if (_isNewerInPlace)
                    message = NEWER_IN_PLACE;

                return new PermissionStatusDto { State = PermissionStateEnum.GRANTED, Message = message };
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[WindowPermission] GNOME Shell could not be asked: " + ex.Message);
                return new PermissionStatusDto { State = PermissionStateEnum.NOT_GRANTED, Message = "GNOME Shell could not be asked: " + ex.Message };
            }
        }

        private void Say(PermissionStatusDto status)
        {
            lock (_lock)
            {
                if (_state == status.State && _message == status.Message)
                    return;

                _state = status.State;
                _message = status.Message;
            }

            _onChanged();
        }


        // ================================================================
        // Dispose
        // ================================================================

        public void Dispose()
        {
            _connection?.Dispose();
        }
    }
}
