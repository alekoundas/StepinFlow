using Core.Enums;
using Core.Models.Dtos;
using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.SystemPermission.Desktop
{
    /// <summary>
    /// Desktop control: StepinFlow may see the screen and press keys and buttons. The desktop grants
    /// both at once, in its permission dialog, as it opens the RemoteDesktop session the screen and
    /// input adapters use. Launch requests it, and Home's card again after a refusal, a stop, or the
    /// desktop ending it. GNOME ends it every time the screen locks or goes blank, and KDE when
    /// another account takes the screen, so after those it is requested again once the person is back.
    /// </summary>
    public sealed class DesktopPermission
    {
        private const string WHILE_AWAY = "The desktop lets no program see the screen or press keys while it is locked or blank, or another account is using it.";

        private readonly RemoteDesktopSession _session;
        private readonly PersonPresence _person;
        private readonly Action _onChanged;

        // Guards the state, its message and the wait's end.
        private readonly Lock _lock = new Lock();

        private PermissionStateEnum _state = PermissionStateEnum.NOT_GRANTED;
        private string _message = string.Empty;

        // Ends the wait for the person to come back; set from the desktop ending the session to the next request.
        private CancellationTokenSource? _returning;

        /// <summary>onChanged is called after every change, on the thread that made it, and must return at once.</summary>
        public DesktopPermission(RemoteDesktopSession session, PersonPresence person, Action onChanged)
        {
            _session = session;
            _person = person;
            _onChanged = onChanged;

            string unsupportedReason = session.UnsupportedReason();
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

        /// <summary>WAITING until the desktop answers. False when it is on, requested or unsupported already.</summary>
        public bool Request()
        {
            lock (_lock)
            {
                if (_state != PermissionStateEnum.NOT_GRANTED)
                    return false;

                _state = PermissionStateEnum.WAITING;
                _message = string.Empty;
            }

            StopWaitingForReturn();
            _onChanged();

            // The session cancels it, dialog and all, when StepinFlow closes.
            _ = OpenAsync(CancellationToken.None);
            return true;
        }

        /// <summary>Closes the session and forgets the desktop's answer. False when it is not on.</summary>
        public bool Stop()
        {
            lock (_lock)
            {
                if (_state != PermissionStateEnum.GRANTED)
                    return false;

                _state = PermissionStateEnum.NOT_GRANTED;
                _message = string.Empty;
            }

            // Forgotten, so the next request shows the desktop's dialog again.
            DesktopPermissionToken.Save(string.Empty);
            _session.Close();

            _onChanged();
            return true;
        }

        /// <summary>Ends the wait for the person to come back: they requested it themselves, or StepinFlow is closing.</summary>
        public void StopWaitingForReturn()
        {
            CancellationTokenSource? returning;
            lock (_lock)
            {
                returning = _returning;
                _returning = null;
            }

            returning?.Cancel();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Opens the session and says how it went. Never throws.
        private async Task OpenAsync(CancellationToken ct)
        {
            string failure = string.Empty;
            try
            {
                await _session.OpenAsync(Ended, ct);
            }
            catch (OperationCanceledException)
            {
                failure = "StepinFlow closed before desktop control was granted.";
            }
            catch (Exception ex)
            {
                failure = ex.Message;
            }

            lock (_lock)
            {
                if (failure.Length > 0)
                {
                    _state = PermissionStateEnum.NOT_GRANTED;
                    _message = failure;
                }
                else if (_state == PermissionStateEnum.WAITING)
                {
                    // Unless Ended came first: the session ended the moment it opened.
                    _state = PermissionStateEnum.GRANTED;
                }
            }

            if (failure.Length > 0)
                Console.Error.WriteLine("[DesktopPermission] Not granted: " + failure);

            _onChanged();
        }

        // The desktop ended the session: stopped from its top bar or tray, the person away, or its
        // connection or a stream failed. A flow executing finds out at its next screenshot or press,
        // which fails with why.
        private void Ended(string reason)
        {
            CancellationTokenSource returning = new CancellationTokenSource();
            lock (_lock)
            {
                _state = PermissionStateEnum.NOT_GRANTED;
                _message = reason;
                _returning = returning;
            }

            _onChanged();
            _ = ComeBackAsync(returning.Token);
        }

        // Requests it again once the person is back, where the desktop ended the session because they
        // left: the restore token answers for the dialog. One they stopped themselves stays off. Never
        // throws.
        private async Task ComeBackAsync(CancellationToken ct)
        {
            try
            {
                if (!await _person.HasLeftAsync(ct))
                    return;

                lock (_lock)
                {
                    if (_state != PermissionStateEnum.NOT_GRANTED)
                        return;

                    _message = WHILE_AWAY;
                }

                Console.Error.WriteLine("[DesktopPermission] The person is away. Requested again once they are back.");
                _session.SetWhyNotOpen(WHILE_AWAY);
                _onChanged();

                await _person.WaitForReturnAsync(ct);
                Request();
            }
            catch (OperationCanceledException)
            {
                // Requested meanwhile, or StepinFlow is closing.
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[DesktopPermission] Stays off: whether the person is away could not be read: " + ex.Message);
            }
        }
    }
}
