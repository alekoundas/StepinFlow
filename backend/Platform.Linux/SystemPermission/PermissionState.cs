using Core.Enums;
using Core.Models.Dtos;

namespace Platform.Linux.SystemPermission
{
    /// <summary>Where a permission stands, and what Home's card says about it. Any thread may read and change it.</summary>
    internal sealed class PermissionState
    {
        private readonly Action _onChanged;
        private readonly Lock _lock = new Lock();
        private PermissionStateEnum _state = PermissionStateEnum.NOT_GRANTED;
        private string _message = string.Empty;

        /// <summary>
        /// UNSUPPORTED where there is a reason for it. onChanged is called after every change, on the
        /// thread that made it, and must return at once.
        /// </summary>
        public PermissionState(string unsupportedReason, bool isGranted, Action onChanged)
        {
            _onChanged = onChanged;

            if (isGranted)
                _state = PermissionStateEnum.GRANTED;

            if (unsupportedReason.Length > 0)
            {
                _state = PermissionStateEnum.UNSUPPORTED;
                _message = unsupportedReason;
            }
        }


        // ================================================================
        // Public methods
        // ================================================================

        public PermissionStatusDto Get()
        {
            lock (_lock)
                return new PermissionStatusDto { State = _state, Message = _message };
        }

        public void Set(PermissionStateEnum state, string message)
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

        /// <summary>Changes it only if it is at from, and answers whether it did.</summary>
        public bool Change(PermissionStateEnum from, PermissionStateEnum to, string message)
        {
            lock (_lock)
            {
                if (_state != from)
                    return false;

                _state = to;
                _message = message;
            }

            _onChanged();
            return true;
        }
    }
}
