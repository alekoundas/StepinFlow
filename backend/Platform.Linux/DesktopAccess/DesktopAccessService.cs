using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;
using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.DesktopAccess
{
    /// <summary>
    /// Whether StepinFlow may see the screen and press keys, for the card on Home. The desktop
    /// grants both at once, in its permission dialog, as it opens the RemoteDesktop session the
    /// adapters use. Launch requests it, and the card again after a refusal or after the desktop
    /// ends it.
    /// </summary>
    public sealed class DesktopAccessService : IDesktopAccessService
    {
        private readonly RemoteDesktopSession _session;
        private readonly IIpcBroadcastService _broadcast;

        // Guards the state and its message.
        private readonly Lock _lock = new Lock();

        private DesktopAccessStateEnum _state = DesktopAccessStateEnum.NOT_GRANTED;
        private string _message = string.Empty;

        public DesktopAccessService(RemoteDesktopSession session, IIpcBroadcastService broadcast)
        {
            _session = session;
            _broadcast = broadcast;

            string unsupportedReason = session.UnsupportedReason();
            if (unsupportedReason.Length > 0)
            {
                _state = DesktopAccessStateEnum.UNSUPPORTED;
                _message = unsupportedReason;
            }
        }


        // ================================================================
        // Public methods
        // ================================================================

        public DesktopAccessStatusDto GetStatus()
        {
            lock (_lock)
                return new DesktopAccessStatusDto { State = _state, Message = _message };
        }

        public bool Request()
        {
            // REQUESTING, told to the card, unless access is granted, requested or unsupported already.
            lock (_lock)
            {
                if (_state != DesktopAccessStateEnum.NOT_GRANTED)
                    return false;

                _state = DesktopAccessStateEnum.REQUESTING;
                _message = string.Empty;
            }

            Broadcast();

            // The session cancels it, dialog and all, when StepinFlow closes.
            _ = OpenAsync(CancellationToken.None);
            return true;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Opens the session and tells the card and the log how it went. Never throws.
        private async Task OpenAsync(CancellationToken ct)
        {
            string failure = string.Empty;
            try
            {
                await _session.OpenAsync(Ended, ct);
            }
            catch (OperationCanceledException)
            {
                failure = "StepinFlow closed before access was granted.";
            }
            catch (Exception ex)
            {
                failure = ex.Message;
            }

            lock (_lock)
            {
                if (failure.Length > 0)
                {
                    _state = DesktopAccessStateEnum.NOT_GRANTED;
                    _message = failure;
                }
                else if (_state == DesktopAccessStateEnum.REQUESTING)
                {
                    // Unless Ended came first: the session ended the moment it opened.
                    _state = DesktopAccessStateEnum.GRANTED;
                }
            }

            if (failure.Length > 0)
                Console.Error.WriteLine("[DesktopAccess] Access was not granted: " + failure);

            Broadcast();
        }

        // The desktop ended the session: stopped from its top bar or tray, or its connection or a stream failed.
        private void Ended(string reason)
        {
            lock (_lock)
            {
                _state = DesktopAccessStateEnum.NOT_GRANTED;
                _message = reason;
            }

            Broadcast();
        }

        // The card on Home follows the state from these.
        private void Broadcast()
        {
            _ = _broadcast.SendAsync(BroadcastTypeEnum.DESKTOP_ACCESS_STATUS_CHANGE, GetStatus()).AsTask();
        }
    }
}
