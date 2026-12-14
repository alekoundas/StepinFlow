using Core.Enums;
using Core.Models.Dtos;
using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.SystemPermission.Desktop
{
    /// <summary>
    /// Desktop control: StepinFlow may see the screen and press keys and buttons. The desktop grants
    /// both at once, in its permission dialog, as it opens the RemoteDesktop session the screen and
    /// input adapters use. Launch requests it, and Home's card again after a refusal, a stop, or the
    /// desktop ending it.
    /// </summary>
    public sealed class DesktopPermission
    {
        private readonly RemoteDesktopSession _session;
        private readonly Action _onChanged;

        // Guards the state and its message.
        private readonly Lock _lock = new Lock();

        private PermissionStateEnum _state = PermissionStateEnum.NOT_GRANTED;
        private string _message = string.Empty;

        /// <summary>onChanged is called after every change, on the thread that made it, and must return at once.</summary>
        public DesktopPermission(RemoteDesktopSession session, Action onChanged)
        {
            _session = session;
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

        // The desktop ended the session: stopped from its top bar or tray, or its connection or a stream
        // failed. A flow executing finds out at its next screenshot or press, which fails with why.
        private void Ended(string reason)
        {
            lock (_lock)
            {
                _state = PermissionStateEnum.NOT_GRANTED;
                _message = reason;
            }

            _onChanged();
        }
    }
}
