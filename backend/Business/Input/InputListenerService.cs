using Core.Enums;
using Core.Models.Business;
using Core.Ports;

namespace Business.Input
{
    /// <summary>
    /// Passes every input on to whoever listens
    /// </summary>
    internal sealed class InputListenerService : IInputListenerService
    {
        private const string CAPTURE_IS_ON = "Input is being captured for something else. Close it and start again.";

        private readonly IInputListenerPlatform _inputListenerPlatform;
        private readonly IIpcBroadcastService _broadcastService;

        // Changed on a request's thread, read on the hook's.
        private readonly Lock _lock = new Lock();
        private bool _isRecording;
        private InputCaptureEnum? _capture;
        private int _keyListeners;

        public event Action<RecordedInput>? InputRecorded;
        public event Action<RecordedInput>? PersonKeyChanged;

        public InputListenerService(IInputListenerPlatform inputListenerPlatform, IIpcBroadcastService broadcastService)
        {
            _inputListenerPlatform = inputListenerPlatform;
            _broadcastService = broadcastService;

            _inputListenerPlatform.InputHeard += OnInputHeard;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public string? StartRecording()
        {
            lock (_lock)
            {
                if (_isRecording)
                    return null;

                if (_capture != null)
                    return CAPTURE_IS_ON;

                // Without it every letter would be kept as the key it is, a password's too.
                string? whyNot = _inputListenerPlatform.StartListeningForText();
                if (whyNot != null)
                    return whyNot;

                _inputListenerPlatform.StartListeningForMouse();
                _isRecording = true;

                return null;
            }
        }

        public void StopRecording()
        {
            lock (_lock)
            {
                if (!_isRecording)
                    return;

                _isRecording = false;
                _inputListenerPlatform.HoldBackPresses([]);
                _inputListenerPlatform.StopListeningForMouse();
                _inputListenerPlatform.StopListeningForText();
            }
        }

        public void HoldBackPresses(IReadOnlyList<PressGesture> gestures)
        {
            // One that comes after the stop would hold them back for good.
            lock (_lock)
            {
                if (_isRecording)
                    _inputListenerPlatform.HoldBackPresses(gestures);
            }
        }

        public string? StartCapture(InputCaptureEnum capture)
        {
            lock (_lock)
            {
                // A window opened again can start before its last stop came.
                if (_capture == capture)
                    return null;

                if (_isRecording)
                    return "A recording is already running.";

                if (_capture != null)
                    return CAPTURE_IS_ON;

                _inputListenerPlatform.StartListeningForMouse();
                _capture = capture;

                return null;
            }
        }

        public void StopCapture(InputCaptureEnum capture)
        {
            lock (_lock)
            {
                if (_capture != capture)
                    return;

                _capture = null;
                _inputListenerPlatform.StopListeningForMouse();
            }
        }

        public void StartListeningForKeys()
        {
            lock (_lock)
                _keyListeners++;
        }

        public void StopListeningForKeys()
        {
            lock (_lock)
                _keyListeners--;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // On the hook's thread, and outside the lock: a handler can stop the recording.
        private void OnInputHeard(RecordedInput input)
        {
            bool isRecording;
            bool isListeningForKeys;
            InputCaptureEnum? capture;

            lock (_lock)
            {
                isRecording = _isRecording;
                isListeningForKeys = _keyListeners > 0;
                capture = _capture;
            }

            if (isListeningForKeys && IsPersonKey(input))
                PersonKeyChanged?.Invoke(input);

            if (isRecording)
                InputRecorded?.Invoke(input);

            if (capture != null)
                _ = _broadcastService.SendAsync(BroadcastOf(capture.Value), input).AsTask();
        }

        private static bool IsPersonKey(RecordedInput input)
        {
            bool isKey = input.Type == RecordedInputTypeEnum.KEY_DOWN || input.Type == RecordedInputTypeEnum.KEY_UP;
            return isKey && !input.IsSimulated;
        }

        // One of its own for each, so a late input is not read by the capture that came after.
        private static BroadcastTypeEnum BroadcastOf(InputCaptureEnum capture)
        {
            switch (capture)
            {
                case InputCaptureEnum.OVERLAY: return BroadcastTypeEnum.OVERLAY_MOUSE_EVENT;
                case InputCaptureEnum.POINT: return BroadcastTypeEnum.POINT_CAPTURE_EVENT;
                case InputCaptureEnum.HOTKEY: return BroadcastTypeEnum.HOTKEY_CAPTURE_EVENT;
                default: throw new ArgumentOutOfRangeException(nameof(capture), capture, null);
            }
        }
    }
}
