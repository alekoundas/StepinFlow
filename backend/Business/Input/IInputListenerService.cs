using Core.Enums;
using Core.Models.Business;

namespace Business.Input
{
    /// <summary>
    /// Who hears the keyboard and the mouse: a recording or one capture, never both, and the debugger's hotkeys beside them.
    /// The handlers of both events run on the hook's thread and must return at once.
    /// </summary>
    public interface IInputListenerService
    {
        /// <summary>Every input while recording.</summary>
        event Action<RecordedInput>? InputRecorded;

        /// <summary>Every key a person presses or lets go while someone listens for keys. A flow's own presses are left out.</summary>
        event Action<RecordedInput>? PersonKeyChanged;

        /// <summary>Null once it records, otherwise why not.</summary>
        string? StartRecording();
        void StopRecording();

        /// <summary>Presses to keep from the application while recording. Empty holds nothing back.</summary>
        void HoldBackPresses(IReadOnlyList<PressGesture> gestures);

        /// <summary>Broadcasts every input to the window that captures. Null once it listens, otherwise why not.</summary>
        string? StartCapture(InputCaptureEnum capture);

        /// <summary>Does nothing while another capture is on.</summary>
        void StopCapture(InputCaptureEnum capture);

        /// <summary>
        /// Raises <see cref="PersonKeyChanged"/> until the matching stop.
        /// Counted, so overlapping callers keep it for as long as they need.
        /// </summary>
        void StartListeningForKeys();
        void StopListeningForKeys();
    }
}
