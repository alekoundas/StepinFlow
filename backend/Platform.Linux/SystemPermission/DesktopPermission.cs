using Core.Enums;
using Core.Models.Dtos;
using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.SystemPermission
{
    /// <summary>
    /// Desktop control: StepinFlow may see the screen and press keys and buttons. The desktop grants
    /// both at once, in its permission dialog, as it opens the RemoteDesktop session the screen and
    /// input adapters use. Launch requests it, and Home's card again after a refusal, a stop, or the
    /// desktop ending it. GNOME ends it every time the screen locks or goes blank, and KDE when
    /// another account takes the screen, so after those it is requested again once the person is back.
    /// </summary>
    internal sealed class DesktopPermission
    {
        private const string WHILE_AWAY = "The desktop lets no program see the screen or press keys while it is locked or blank, or another account is using it.";

        private readonly RemoteDesktopSession _session;
        private readonly DesktopPermissionToken _token;
        private readonly PersonPresence _person;
        private readonly PermissionState _state;

        // Ends the wait for the person to come back, from the last time the desktop ended the session.
        private CancellationTokenSource? _returning;

        public DesktopPermission(RemoteDesktopSession session, DesktopPermissionToken token, PersonPresence person, Action onChanged)
        {
            _session = session;
            _token = token;
            _person = person;
            _state = new PermissionState(session.UnsupportedReason(), isGranted: false, onChanged);
        }


        // ================================================================
        // Public methods
        // ================================================================

        public PermissionStatusDto GetStatus()
        {
            return _state.Get();
        }

        /// <summary>WAITING until the desktop answers. False when it is on, requested or unsupported already.</summary>
        public bool Request()
        {
            if (!_state.Change(PermissionStateEnum.NOT_GRANTED, PermissionStateEnum.WAITING, string.Empty))
                return false;

            StopWaitingForReturn();

            // The session cancels it, dialog and all, when StepinFlow closes.
            _ = OpenAsync(CancellationToken.None);
            return true;
        }

        /// <summary>Closes the session and forgets the desktop's answer. False when it is not on.</summary>
        public bool Stop()
        {
            if (!_state.Change(PermissionStateEnum.GRANTED, PermissionStateEnum.NOT_GRANTED, string.Empty))
                return false;

            // Forgotten, so the next request shows the desktop's dialog again.
            _token.Save(string.Empty);
            _session.Close();
            return true;
        }

        /// <summary>Ends the wait for the person to come back: they requested it themselves, or StepinFlow is closing.</summary>
        public void StopWaitingForReturn()
        {
            _returning?.Cancel();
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

            if (failure.Length > 0)
            {
                Console.Error.WriteLine("[DesktopPermission] Not granted: " + failure);
                _state.Set(PermissionStateEnum.NOT_GRANTED, failure);
                return;
            }

            // Unless Ended came first: the session ended the moment it opened.
            _state.Change(PermissionStateEnum.WAITING, PermissionStateEnum.GRANTED, string.Empty);
        }

        // The desktop ended the session: stopped from its top bar or tray, the person away, or its
        // connection or a stream failed. A flow executing finds out at its next screenshot or press,
        // which fails with why.
        private void Ended(string reason)
        {
            CancellationTokenSource returning = new CancellationTokenSource();
            _returning = returning;
            _state.Set(PermissionStateEnum.NOT_GRANTED, reason);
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

                // Only the message changes, unless it was requested meanwhile.
                if (!_state.Change(PermissionStateEnum.NOT_GRANTED, PermissionStateEnum.NOT_GRANTED, WHILE_AWAY))
                    return;

                Console.Error.WriteLine("[DesktopPermission] The person is away. Requested again once they are back.");
                _session.SetWhyNotOpen(WHILE_AWAY);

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
