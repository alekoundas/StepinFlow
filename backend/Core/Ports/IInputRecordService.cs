
using Core.Models.Business;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)
    public interface IInputRecordService
    {
        /// <summary>
        /// Raised for every recorded input while any mode is active. 
        /// Handlers run on the hook thread and must return immediately.
        /// </summary>
        public event Action<RecordedInput>? ActionRecorded;

        /// <summary>
        /// Every key a person presses or lets go, as a KEY_DOWN or KEY_UP, whatever window is in
        /// front, while something listens: for hotkeys that work anywhere. A key a flow presses is
        /// not raised - the hook marks it as simulated. Handlers run on the hook thread and must
        /// return immediately.
        /// </summary>
        public event Action<RecordedInput>? PersonKeyChanged;

        /// <summary>
        /// Raise <see cref="PersonKeyChanged"/> until the matching stop. Counted, so two listeners
        /// that overlap each keep it on for as long as they need.
        /// </summary>
        public void StartListeningForKeys();
        public void StopListeningForKeys();

        /// <summary>
        /// Runs the hook until it is cancelled, and it can run again after: from launch on Windows,
        /// and on Linux while input monitoring is on. Throws why when the hook cannot start.
        /// </summary>
        public Task StartGlobalHookAsync(CancellationToken ct);

        /// <summary>Null once it listens, otherwise why it cannot.</summary>
        public Task<string?> StartRecordingAllAsync();
        public Task<bool> StopRecordingAllAsync();

        /// <summary>
        /// While recording, a press matching one of these is held back from the application, and
        /// so is its release; both are still raised, with <see cref="RecordedInput.Gesture"/> set.
        /// Empty holds nothing back. Windows and macOS only: on Linux the press goes through too.
        /// </summary>
        public void HoldBackPresses(IReadOnlyList<PressGesture> gestures);


        public Task<bool> StartRecordingOverlayAsync();
        public Task<bool> StopRecordingOverlayAsync();

        // Broadcasts button and key events 
        public Task<bool> StartRecordingPointCaptureAsync();
        public Task<bool> StopRecordingPointCaptureAsync();

        // Broadcasts every key 
        public Task<bool> StartRecordingHotkeyAsync();
        public Task<bool> StopRecordingHotkeyAsync();
    }
}
