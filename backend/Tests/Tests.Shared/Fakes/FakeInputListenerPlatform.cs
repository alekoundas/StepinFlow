using Core.Enums;
using Core.Models.Business;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>Hears only the inputs a test raises, and keeps what it was asked to listen for.</summary>
    public sealed class FakeInputListenerPlatform : IInputListenerPlatform
    {
        public event Action<RecordedInput>? InputHeard;

        public List<string> Calls { get; } = new List<string>();

        /// <summary>Why what a key types cannot be heard. Null when it can.</summary>
        public string? WhyNoText { get; set; }

        /// <summary>How many times the global hook was started.</summary>
        public int TimesHooked { get; private set; }

        public void Raise(RecordedInputTypeEnum type)
        {
            Raise(new RecordedInput { Type = type });
        }

        public void Raise(RecordedInput input)
        {
            InputHeard?.Invoke(input);
        }

        public void RaiseKey(string name, bool isSimulated = false)
        {
            InputHeard?.Invoke(new RecordedInput { Type = RecordedInputTypeEnum.KEY_DOWN, KeyChar = name, IsSimulated = isSimulated });
        }

        public Task StartGlobalHookAsync(CancellationToken ct)
        {
            TimesHooked++;
            return Task.CompletedTask;
        }

        public void StartListeningForMouse()
        {
            Calls.Add("listen for mouse");
        }

        public void StopListeningForMouse()
        {
            Calls.Add("stop mouse");
        }

        public string? StartListeningForText()
        {
            Calls.Add("listen for text");
            return WhyNoText;
        }

        public void StopListeningForText()
        {
            Calls.Add("stop text");
        }

        public void HoldBackPresses(IReadOnlyList<PressGesture> gestures)
        {
            Calls.Add($"hold back {gestures.Count}");
        }
    }
}
