using Business.Input;
using Core.Enums;
using Core.Models.Business;

namespace Business.Tests.Fakes
{
    /// <summary>A listener a test drives by hand: what it raises is what the session hears.</summary>
    public sealed class FakeInputListenerService : IInputListenerService
    {
        public event Action<RecordedInput>? InputRecorded;
        public event Action<RecordedInput>? PersonKeyChanged;

        public bool IsRecording { get; private set; }

        /// <summary>What the session last asked to hold back.</summary>
        public IReadOnlyList<PressGesture> HeldBack { get; private set; } = [];

        public void Raise(RecordedInput input)
        {
            InputRecorded?.Invoke(input);
        }

        public int KeyListeners { get; private set; }

        public void StartListeningForKeys()
        {
            KeyListeners++;
        }

        public void StopListeningForKeys()
        {
            KeyListeners--;
        }

        /// <summary>A person pressing a key, by the hook's name for it, such as "VcF9". Heard only while something listens.</summary>
        public void Press(string key)
        {
            if (KeyListeners > 0)
                PersonKeyChanged?.Invoke(new RecordedInput { Type = RecordedInputTypeEnum.KEY_DOWN, KeyChar = key });
        }

        public void Release(string key)
        {
            if (KeyListeners > 0)
                PersonKeyChanged?.Invoke(new RecordedInput { Type = RecordedInputTypeEnum.KEY_UP, KeyChar = key });
        }

        /// <summary>Why the next start is refused, as on a Linux desktop that does not say which layout is active.</summary>
        public string? WhyNot { get; set; }

        public string? StartRecording()
        {
            IsRecording = WhyNot == null;
            return WhyNot;
        }

        public void StopRecording()
        {
            IsRecording = false;
            HeldBack = [];
        }

        public void HoldBackPresses(IReadOnlyList<PressGesture> gestures)
        {
            HeldBack = gestures;
        }

        public string? StartCapture(InputCaptureEnum capture)
        {
            throw new NotImplementedException();
        }

        public void StopCapture(InputCaptureEnum capture)
        {
            throw new NotImplementedException();
        }
    }
}
