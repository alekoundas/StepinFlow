using Business.Input;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Business;
using Core.Ports;

namespace Business.Tests.Input
{
    /// <summary>Who hears the keyboard and the mouse: one at a time, and only what they asked for.</summary>
    public sealed class InputListenerServiceTests
    {
        private const string CAPTURE_IS_ON = "Input is being captured for something else. Close it and start again.";

        private static readonly PressGesture CHECK = PressGesture.Parse(RecordingGestureEnum.CHECK, "VcLeftControl+LEFT_BUTTON")!;

        private readonly FakeInputListenerPlatform _machine = new FakeInputListenerPlatform();
        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();
        private readonly List<RecordedInputTypeEnum> _recorded = new List<RecordedInputTypeEnum>();
        private readonly List<string?> _personKeys = new List<string?>();
        private readonly InputListenerService _service;

        public InputListenerServiceTests()
        {
            _service = new InputListenerService(_machine, _broadcast);
            _service.InputRecorded += x => _recorded.Add(x.Type);
            _service.PersonKeyChanged += x => _personKeys.Add(x.KeyChar);
        }


        // ================================================================
        // A recording
        // ================================================================

        [Fact]
        public void A_recording_gets_every_input_until_its_stop_and_no_window_gets_any()
        {
            _machine.Raise(RecordedInputTypeEnum.KEY_DOWN);

            _service.StartRecording().ShouldBeNull();
            _machine.Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            _machine.Raise(RecordedInputTypeEnum.KEY_TYPED);

            _service.StopRecording();
            _machine.Raise(RecordedInputTypeEnum.KEY_UP);

            _recorded.ShouldBe([RecordedInputTypeEnum.BUTTON_DOWN, RecordedInputTypeEnum.KEY_TYPED]);
            _broadcast.Sent.ShouldBeEmpty();
        }

        [Fact]
        public void A_recording_hears_the_typed_text_and_the_mouse_until_its_stop()
        {
            _service.StartRecording();
            _machine.Calls.ShouldBe(["listen for text", "listen for mouse"]);

            _machine.Calls.Clear();
            _service.StopRecording();
            _machine.Calls.ShouldBe(["hold back 0", "stop mouse", "stop text"]);

            _machine.Calls.Clear();
            _service.StopRecording();
            _machine.Calls.ShouldBeEmpty();
        }

        // Kept key by key, a password would stand in the flow as the presses that make it.
        [Fact]
        public void A_recording_is_refused_with_why_when_what_is_typed_cannot_be_told()
        {
            _machine.WhyNoText = "What you type cannot be recorded: the desktop did not say.";

            _service.StartRecording().ShouldBe(_machine.WhyNoText);
            _machine.Raise(RecordedInputTypeEnum.KEY_DOWN);

            _recorded.ShouldBeEmpty();
            _machine.Calls.ShouldBe(["listen for text"]);
        }

        [Fact]
        public void A_recording_is_refused_while_a_capture_is_on()
        {
            _service.StartCapture(InputCaptureEnum.HOTKEY);
            _machine.Calls.Clear();

            _service.StartRecording().ShouldBe(CAPTURE_IS_ON);
            _machine.Calls.ShouldBeEmpty();
        }

        // Held back after the stop, a Ctrl + click would never reach any program again.
        [Fact]
        public void Presses_are_held_back_only_while_recording()
        {
            _service.HoldBackPresses([CHECK]);
            _service.StartRecording();
            _machine.Calls.Clear();

            _service.HoldBackPresses([CHECK]);
            _machine.Calls.ShouldBe(["hold back 1"]);

            _service.StopRecording();
            _machine.Calls.Clear();
            _service.HoldBackPresses([CHECK]);
            _machine.Calls.ShouldBeEmpty();
        }


        // ================================================================
        // A capture
        // ================================================================

        [Theory]
        [InlineData(InputCaptureEnum.OVERLAY, BroadcastTypeEnum.OVERLAY_MOUSE_EVENT)]
        [InlineData(InputCaptureEnum.POINT, BroadcastTypeEnum.POINT_CAPTURE_EVENT)]
        [InlineData(InputCaptureEnum.HOTKEY, BroadcastTypeEnum.HOTKEY_CAPTURE_EVENT)]
        public void A_capture_is_broadcast_as_its_own_until_its_stop(InputCaptureEnum capture, BroadcastTypeEnum broadcast)
        {
            _service.StartCapture(capture).ShouldBeNull();
            _machine.Raise(RecordedInputTypeEnum.BUTTON_DOWN);

            _service.StopCapture(capture);
            _machine.Raise(RecordedInputTypeEnum.BUTTON_UP);

            _broadcast.Sent.Select(x => (x.Type, ((RecordedInput)x.Payload!).Type)).ShouldBe([(broadcast, RecordedInputTypeEnum.BUTTON_DOWN)]);
            _recorded.ShouldBeEmpty();
            _machine.Calls.ShouldBe(["listen for mouse", "stop mouse"]);
        }

        // Its last stop can still be on its way when a window opens again.
        [Fact]
        public void The_same_capture_started_again_is_one()
        {
            _service.StartCapture(InputCaptureEnum.OVERLAY);
            _service.StartCapture(InputCaptureEnum.OVERLAY).ShouldBeNull();
            _service.StopCapture(InputCaptureEnum.OVERLAY);

            _machine.Calls.ShouldBe(["listen for mouse", "stop mouse"]);
        }

        [Fact]
        public void Another_capture_is_refused_and_its_stop_leaves_the_first_alone()
        {
            _service.StartCapture(InputCaptureEnum.POINT);

            _service.StartCapture(InputCaptureEnum.HOTKEY).ShouldBe(CAPTURE_IS_ON);
            _service.StopCapture(InputCaptureEnum.HOTKEY);
            _machine.Raise(RecordedInputTypeEnum.BUTTON_DOWN);

            _broadcast.Sent.ShouldHaveSingleItem().Type.ShouldBe(BroadcastTypeEnum.POINT_CAPTURE_EVENT);
        }

        [Fact]
        public void A_capture_is_refused_while_recording_and_the_recording_goes_on()
        {
            _service.StartRecording();

            _service.StartCapture(InputCaptureEnum.OVERLAY).ShouldBe("A recording is already running.");
            _service.StopCapture(InputCaptureEnum.OVERLAY);
            _machine.Raise(RecordedInputTypeEnum.BUTTON_DOWN);

            _recorded.ShouldBe([RecordedInputTypeEnum.BUTTON_DOWN]);
        }


        // ================================================================
        // A person's keys
        // ================================================================

        [Fact]
        public void A_person_s_keys_are_heard_until_the_last_listener_stops()
        {
            _machine.RaiseKey("before");

            _service.StartListeningForKeys();
            _service.StartListeningForKeys();
            _service.StopListeningForKeys();
            _machine.RaiseKey("one listener left");

            _service.StopListeningForKeys();
            _machine.RaiseKey("after");

            _personKeys.ShouldBe(["one listener left"]);
        }

        // A flow that presses F9 must not pause itself.
        [Fact]
        public void Only_keys_are_a_person_s_and_never_a_flow_s_own()
        {
            _service.StartListeningForKeys();

            _machine.RaiseKey("VcF9", isSimulated: true);
            _machine.Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            _machine.Raise(RecordedInputTypeEnum.KEY_TYPED);
            _machine.RaiseKey("VcF8");

            _personKeys.ShouldBe(["VcF8"]);
        }

        [Fact]
        public void The_debugger_s_keys_are_heard_beside_a_recording()
        {
            _service.StartRecording();
            _service.StartListeningForKeys();

            _machine.RaiseKey("VcF9");

            _personKeys.ShouldBe(["VcF9"]);
            _recorded.ShouldBe([RecordedInputTypeEnum.KEY_DOWN]);
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class FakeInputListenerPlatform : IInputListenerPlatform
        {
            public event Action<RecordedInput>? InputHeard;

            public List<string> Calls { get; } = new List<string>();

            public string? WhyNoText { get; set; }

            public void Raise(RecordedInputTypeEnum type)
            {
                InputHeard?.Invoke(new RecordedInput { Type = type });
            }

            public void RaiseKey(string name, bool isSimulated = false)
            {
                InputHeard?.Invoke(new RecordedInput { Type = RecordedInputTypeEnum.KEY_DOWN, KeyChar = name, IsSimulated = isSimulated });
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

            public Task StartGlobalHookAsync(CancellationToken ct)
            {
                throw new NotImplementedException();
            }
        }
    }
}
