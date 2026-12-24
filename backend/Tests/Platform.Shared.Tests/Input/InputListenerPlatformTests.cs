using System.Drawing;
using System.Threading.Channels;
using Core.Enums;
using Core.Enums.Business;
using Core.Models.Business;
using Core.Ports;
using Microsoft.Extensions.Time.Testing;
using Platform.Shared.Input;
using SharpHook.Data;
using SharpHook.Providers;

namespace Platform.Shared.Tests.Input
{
    /// <summary>
    /// What the listener reports of each input. The test raises them: no hook runs. The keys are told as on
    /// Linux, whose hook says which one went down and not what it typed, but where a test says otherwise.
    /// </summary>
    public sealed class InputListenerPlatformTests : IAsyncLifetime
    {
        private const ushort E_KEY = 18;
        private const ushort ENTER_KEY = 28;
        private const ushort RIGHT_ALT = 100;
        private const ushort F8_KEY = 66;

        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(5);

        private readonly FakeHook _hook = new FakeHook();
        private readonly FakeMousePlatform _mouse = new FakeMousePlatform();
        private readonly FakeTimeProvider _clock = new FakeTimeProvider();
        private readonly FakeKeyTextService _keyText = new FakeKeyTextService();
        private readonly CancellationTokenSource _stopping = new CancellationTokenSource();
        private readonly Channel<RecordedInput> _heard = Channel.CreateUnbounded<RecordedInput>();
        private readonly InputListenerPlatform _platform;
        private Task _listening = Task.CompletedTask;

        public InputListenerPlatformTests()
        {
            _platform = new InputListenerPlatform(_mouse, _clock, _keyText, _hook);
            _platform.InputHeard += x => _heard.Writer.TryWrite(x);
        }

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        public async ValueTask InitializeAsync()
        {
            _listening = _platform.StartGlobalHookAsync(_stopping.Token);
            await _hook.Started.WaitAsync(LONG_ENOUGH, Ct);
        }

        public async ValueTask DisposeAsync()
        {
            await _stopping.CancelAsync();
            await _listening.WaitAsync(LONG_ENOUGH, CancellationToken.None);

            _platform.Dispose();
            _hook.Dispose();
            _stopping.Dispose();
        }


        // ================================================================
        // The keyboard
        // ================================================================

        [Fact]
        public async Task What_a_key_typed_comes_right_after_it()
        {
            _keyText.TextByKey[E_KEY] = "ε";
            _platform.StartListeningForText().ShouldBeNull();

            _hook.Tap(KeyCode.VcE, E_KEY);

            (await HearKeysAsync(3)).ShouldBe(
            [
                (RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.E, null),
                (RecordedInputTypeEnum.KEY_TYPED, KeyCodeEnum.E, "ε"),
                (RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.E, null),
            ]);
        }

        // Its part comes with the next key, and the recording must not take it for a held Alt.
        [Fact]
        public async Task A_key_that_only_shapes_the_next_one_typed_nothing_yet()
        {
            _keyText.TextByKey[RIGHT_ALT] = "";
            _platform.StartListeningForText();

            _hook.Tap(KeyCode.VcRightAlt, RIGHT_ALT);

            (await HearKeysAsync(3)).ShouldBe(
            [
                (RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.RightAlt, null),
                (RecordedInputTypeEnum.KEY_TYPED, KeyCodeEnum.RightAlt, ""),
                (RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.RightAlt, null),
            ]);
        }

        [Fact]
        public async Task A_key_that_types_no_text_is_only_pressed()
        {
            _platform.StartListeningForText();

            _hook.Tap(KeyCode.VcEnter, ENTER_KEY);

            (await HearKeysAsync(2)).ShouldBe(
            [
                (RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.Enter, null),
                (RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.Enter, null),
            ]);
        }

        // By the system's own code for each key, in the order they happened.
        [Fact]
        public async Task The_keys_and_the_clicks_reach_the_key_text_service()
        {
            _platform.StartListeningForText();
            _platform.StartListeningForMouse();

            _hook.Tap(KeyCode.VcE, E_KEY);
            _hook.Click();
            _hook.Tap(KeyCode.VcEnter, ENTER_KEY);
            await HearAsync(6);

            _platform.StopListeningForText();
            _keyText.Calls.ShouldBe(["start", "press 18", "release 18", "click", "press 28", "release 28", "stop"]);
        }

        [Fact]
        public void Why_what_is_typed_cannot_be_told_is_said()
        {
            _keyText.WhyNot = "What you type cannot be recorded: the desktop did not say.";

            _platform.StartListeningForText().ShouldBe(_keyText.WhyNot);
        }

        // As on Windows, whose hook is asked for it: it costs time at every key, whoever listens.
        [Fact]
        public async Task Without_a_key_text_service_the_hook_says_what_was_typed()
        {
            using FakeHook hook = new FakeHook();
            using CancellationTokenSource stopping = new CancellationTokenSource();
            using InputListenerPlatform platform = new InputListenerPlatform(_mouse, _clock, null, hook);
            platform.InputHeard += x => _heard.Writer.TryWrite(x);

            Task listening = platform.StartGlobalHookAsync(stopping.Token);
            await hook.Started.WaitAsync(LONG_ENOUGH, Ct);
            hook.KeyTypedEnabled.ShouldBeFalse();

            platform.StartListeningForText().ShouldBeNull();
            hook.KeyTypedEnabled.ShouldBeTrue();

            hook.Raise(new UioHookEvent { Type = EventType.KeyPressed, Keyboard = new KeyboardEventData { KeyCode = KeyCode.VcE } });
            hook.Raise(new UioHookEvent { Type = EventType.KeyTyped, Keyboard = new KeyboardEventData { KeyCode = KeyCode.VcE, RawKeyChar = 'é' } });
            (await HearKeysAsync(2)).ShouldBe(
            [
                (RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.E, null),
                (RecordedInputTypeEnum.KEY_TYPED, KeyCodeEnum.E, "é"),
            ]);

            platform.StopListeningForText();
            hook.KeyTypedEnabled.ShouldBeFalse();

            await stopping.CancelAsync();
            await listening.WaitAsync(LONG_ENOUGH, Ct);
        }

        [Fact]
        public async Task A_key_a_program_pressed_is_marked()
        {
            _hook.Raise(new UioHookEvent { Type = EventType.KeyPressed, Mask = EventMask.SimulatedEvent, Keyboard = new KeyboardEventData { KeyCode = KeyCode.VcF9 } });
            _hook.Raise(new UioHookEvent { Type = EventType.KeyPressed, Keyboard = new KeyboardEventData { KeyCode = KeyCode.VcF9 } });

            (await HearAsync(2)).Select(x => (x.KeyChar, x.IsSimulated)).ShouldBe([("VcF9", true), ("VcF9", false)]);
        }


        // ================================================================
        // The mouse
        // ================================================================

        [Fact]
        public async Task The_mouse_is_heard_only_while_it_is_asked_for()
        {
            _hook.Click();
            _hook.Tap(KeyCode.VcE, E_KEY);
            (await HearAsync(2)).Select(x => x.Type).ShouldBe([RecordedInputTypeEnum.KEY_DOWN, RecordedInputTypeEnum.KEY_UP]);

            _platform.StartListeningForMouse();
            _hook.Click();
            (await HearAsync(2)).Select(x => x.Type).ShouldBe([RecordedInputTypeEnum.BUTTON_DOWN, RecordedInputTypeEnum.BUTTON_UP]);

            _platform.StopListeningForMouse();
            _hook.Click();
            _hook.Tap(KeyCode.VcE, E_KEY);
            (await HearAsync(2)).Select(x => x.Type).ShouldBe([RecordedInputTypeEnum.KEY_DOWN, RecordedInputTypeEnum.KEY_UP]);
        }

        // On Linux the stream stays awake with it, so a press is placed where it happened.
        [Fact]
        public void The_cursor_is_followed_while_the_mouse_is_heard()
        {
            _platform.StartListeningForMouse();
            _mouse.Followers.ShouldBe(1);

            _platform.StopListeningForMouse();
            _mouse.Followers.ShouldBe(0);
        }

        // Wayland's hook gives a press no place, so on Linux the screen's stream says it.
        [Fact]
        public async Task A_press_is_placed_by_who_knows_where_the_cursor_is()
        {
            _mouse.Cursor = new Point(700, 500);
            _platform.StartListeningForMouse();

            _hook.Click(30, 40);

            RecordedInput press = (await HearAsync(2))[0];
            Point place = OperatingSystem.IsLinux() ? new Point(700, 500) : new Point(30, 40);
            (press.CursorButtonType, press.PhysicalX, press.PhysicalY).ShouldBe((CursorButtonTypeEnum.LEFT_BUTTON, place.X, place.Y));
        }

        [Fact]
        public async Task A_press_nobody_can_place_is_dropped()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Everywhere else the hook gives the place itself.");

            _mouse.Cursor = null;
            _platform.StartListeningForMouse();

            _hook.Click();
            _hook.Tap(KeyCode.VcE, E_KEY);

            (await HearAsync(1))[0].Type.ShouldBe(RecordedInputTypeEnum.KEY_DOWN);
        }

        [Fact]
        public async Task A_drag_is_heard_as_often_as_the_overlay_can_redraw()
        {
            UioHookEvent drag = new UioHookEvent { Type = EventType.MouseDragged };
            _platform.StartListeningForMouse();

            _hook.Raise(drag);
            _hook.Raise(drag);
            _hook.Tap(KeyCode.VcE, E_KEY);
            (await HearAsync(3)).Select(x => x.Type).ShouldBe([RecordedInputTypeEnum.CURSOR_DRAG, RecordedInputTypeEnum.KEY_DOWN, RecordedInputTypeEnum.KEY_UP]);

            _clock.Advance(TimeSpan.FromMilliseconds(16));
            _hook.Raise(drag);
            (await HearAsync(1))[0].Type.ShouldBe(RecordedInputTypeEnum.CURSOR_DRAG);
        }

        // Three lines a notch, the default in the Windows mouse options: 360 units instead of 120.
        [Fact]
        public async Task A_scroll_says_which_way_it_went_and_what_a_notch_is()
        {
            _mouse.LinesPerNotch = 3;
            _platform.StartListeningForMouse();

            _hook.Raise(new UioHookEvent
            {
                Type = EventType.MouseWheel,
                Wheel = new MouseWheelEventData { Type = MouseWheelScrollType.UnitScroll, Direction = MouseWheelScrollDirection.Vertical, Rotation = -720, Delta = 120 },
            });

            RecordedInput scroll = (await HearAsync(1))[0];
            (scroll.ScrollDirection, scroll.ScrollRotation, scroll.ScrollUnitsPerNotch).ShouldBe((CursorScrollDirectionTypeEnum.DOWN, 720, 360));
        }


        // ================================================================
        // Gestures
        // ================================================================

        [Fact]
        public async Task A_click_that_marks_is_heard_as_its_gesture_and_held_back_with_its_release()
        {
            MouseEventData left = new MouseEventData { Button = MouseButton.Button1 };
            _platform.HoldBackPresses([Check("VcLeftControl+LEFT_BUTTON")]);
            _platform.StartListeningForMouse();

            EventMask pressed = _hook.Raise(new UioHookEvent { Type = EventType.MousePressed, Mask = EventMask.LeftCtrl, Mouse = left });
            EventMask released = _hook.Raise(new UioHookEvent { Type = EventType.MouseReleased, Mask = EventMask.LeftCtrl, Mouse = left });
            _hook.Tap(KeyCode.VcE, E_KEY);

            pressed.HasFlag(EventMask.SuppressEvent).ShouldBeTrue();
            released.HasFlag(EventMask.SuppressEvent).ShouldBeTrue();
            (await HearAsync(3)).Select(x => (x.Type, x.Gesture)).ShouldBe(
            [
                (RecordedInputTypeEnum.GESTURE, RecordingGestureEnum.CHECK),
                (RecordedInputTypeEnum.KEY_DOWN, null),
                (RecordedInputTypeEnum.KEY_UP, null),
            ]);
        }

        // Its press says no place on any system, so the mouse is asked.
        [Fact]
        public async Task A_key_that_marks_does_it_where_the_cursor_is()
        {
            _mouse.Cursor = new Point(700, 500);
            _platform.HoldBackPresses([Check("VcLeftControl+VcF8")]);

            EventMask pressed = _hook.Raise(Key(EventType.KeyPressed, EventMask.LeftCtrl));
            EventMask released = _hook.Raise(Key(EventType.KeyReleased, EventMask.LeftCtrl));
            _hook.Tap(KeyCode.VcE, E_KEY);

            pressed.HasFlag(EventMask.SuppressEvent).ShouldBeTrue();
            released.HasFlag(EventMask.SuppressEvent).ShouldBeTrue();

            List<RecordedInput> heard = await HearAsync(3);
            heard.Select(x => x.Type).ShouldBe([RecordedInputTypeEnum.GESTURE, RecordedInputTypeEnum.KEY_DOWN, RecordedInputTypeEnum.KEY_UP]);
            (heard[0].Gesture, heard[0].PhysicalX, heard[0].PhysicalY).ShouldBe((RecordingGestureEnum.CHECK, 700, 500));
        }

        // A held key repeats, and the first press already paused the recording to ask what it was for.
        [Fact]
        public async Task A_key_held_down_marks_once_and_is_held_back_until_it_is_let_go()
        {
            _platform.HoldBackPresses([Check("VcLeftControl+VcF8")]);

            _hook.Raise(Key(EventType.KeyPressed, EventMask.LeftCtrl));
            (await HearAsync(1))[0].Type.ShouldBe(RecordedInputTypeEnum.GESTURE);
            _platform.HoldBackPresses([]);

            EventMask repeated = _hook.Raise(Key(EventType.KeyPressed, EventMask.LeftCtrl));
            EventMask released = _hook.Raise(Key(EventType.KeyReleased, EventMask.LeftCtrl));
            EventMask pressedAgain = _hook.Raise(Key(EventType.KeyPressed, EventMask.LeftCtrl));

            repeated.HasFlag(EventMask.SuppressEvent).ShouldBeTrue();
            released.HasFlag(EventMask.SuppressEvent).ShouldBeTrue();
            pressedAgain.HasFlag(EventMask.SuppressEvent).ShouldBeFalse();
            (await HearAsync(1)).Select(x => (x.Type, x.KeyChar)).ShouldBe([(RecordedInputTypeEnum.KEY_DOWN, "VcF8")]);
        }

        [Fact]
        public async Task A_key_that_marks_where_nobody_knows_the_cursor_is_dropped()
        {
            _mouse.Cursor = null;
            _platform.HoldBackPresses([Check("VcLeftControl+VcF8")]);

            _hook.Raise(Key(EventType.KeyPressed, EventMask.LeftCtrl));
            _hook.Raise(Key(EventType.KeyReleased, EventMask.LeftCtrl));
            _hook.Tap(KeyCode.VcE, E_KEY);

            (await HearAsync(1))[0].KeyCode.ShouldBe(KeyCodeEnum.E);
        }

        // On Linux the application got the key too, so the next one is typed after it.
        [Fact]
        public async Task The_key_text_service_is_told_of_a_key_that_marks_and_nothing_is_typed()
        {
            _keyText.TextByKey[F8_KEY] = "8";
            _platform.StartListeningForText();
            _platform.HoldBackPresses([Check("VcLeftControl+VcF8")]);

            _hook.Raise(Key(EventType.KeyPressed, EventMask.LeftCtrl));
            _hook.Raise(Key(EventType.KeyReleased, EventMask.LeftCtrl));
            _hook.Tap(KeyCode.VcEnter, ENTER_KEY);

            (await HearAsync(3)).Select(x => x.Type).ShouldBe([RecordedInputTypeEnum.GESTURE, RecordedInputTypeEnum.KEY_DOWN, RecordedInputTypeEnum.KEY_UP]);
            _keyText.Calls.ShouldBe(["start", "press 66", "release 66", "press 28", "release 28"]);
        }

        [Fact]
        public async Task With_nothing_to_hold_back_the_same_press_is_a_click()
        {
            _platform.HoldBackPresses([Check("VcLeftControl+LEFT_BUTTON")]);
            _platform.HoldBackPresses([]);
            _platform.StartListeningForMouse();

            EventMask pressed = _hook.Raise(new UioHookEvent { Type = EventType.MousePressed, Mask = EventMask.LeftCtrl, Mouse = new MouseEventData { Button = MouseButton.Button1 } });

            pressed.HasFlag(EventMask.SuppressEvent).ShouldBeFalse();
            (await HearAsync(1))[0].Type.ShouldBe(RecordedInputTypeEnum.BUTTON_DOWN);
        }

        [Theory]
        [InlineData(EventMask.None)]
        [InlineData(EventMask.LeftCtrl | EventMask.LeftShift)]
        public async Task The_same_key_with_other_modifiers_is_an_ordinary_key(EventMask held)
        {
            _platform.HoldBackPresses([Check("VcLeftControl+VcF8")]);

            EventMask pressed = _hook.Raise(Key(EventType.KeyPressed, held));

            pressed.HasFlag(EventMask.SuppressEvent).ShouldBeFalse();
            (await HearAsync(1)).Select(x => (x.Type, x.KeyChar)).ShouldBe([(RecordedInputTypeEnum.KEY_DOWN, "VcF8")]);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static PressGesture Check(string combination)
        {
            return PressGesture.Parse(RecordingGestureEnum.CHECK, combination).ShouldNotBeNull();
        }

        private static UioHookEvent Key(EventType type, EventMask held)
        {
            return new UioHookEvent { Type = type, Mask = held, Keyboard = new KeyboardEventData { KeyCode = KeyCode.VcF8, RawCode = F8_KEY } };
        }

        private async Task<List<RecordedInput>> HearAsync(int count)
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            timeout.CancelAfter(LONG_ENOUGH);

            List<RecordedInput> heard = new List<RecordedInput>();
            while (heard.Count < count)
                heard.Add(await _heard.Reader.ReadAsync(timeout.Token));

            return heard;
        }

        private async Task<List<(RecordedInputTypeEnum Type, KeyCodeEnum? Key, string? Typed)>> HearKeysAsync(int count)
        {
            List<RecordedInput> heard = await HearAsync(count);
            return heard.Select(x => (x.Type, x.KeyCode, x.TypedCharacter)).ToList();
        }


        // ================================================================
        // Private types
        // ================================================================

        // SharpHook without its library: it says it started, and raises what the test tells it to.
        private sealed class FakeHook : IGlobalHookProvider, IDisposable
        {
            private readonly ManualResetEventSlim _stop = new ManualResetEventSlim();
            private readonly TaskCompletionSource _started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            private DispatchProc? _dispatch;
            private nint _userData;

            public Task Started
            {
                get { return _started.Task; }
            }

            public bool KeyTypedEnabled { get; set; }

            public void Tap(KeyCode key, ushort systemKeyCode)
            {
                KeyboardEventData data = new KeyboardEventData { KeyCode = key, RawCode = systemKeyCode };
                Raise(new UioHookEvent { Type = EventType.KeyPressed, Keyboard = data });
                Raise(new UioHookEvent { Type = EventType.KeyReleased, Keyboard = data });
            }

            public void Click(short x = 0, short y = 0)
            {
                MouseEventData data = new MouseEventData { Button = MouseButton.Button1, X = x, Y = y };
                Raise(new UioHookEvent { Type = EventType.MousePressed, Mouse = data });
                Raise(new UioHookEvent { Type = EventType.MouseReleased, Mouse = data });
            }

            // What the hook made of its mask, which tells the system whether to hold the input back.
            public EventMask Raise(UioHookEvent input)
            {
                _dispatch?.Invoke(ref input, _userData);
                return input.Mask;
            }

            public void SetDispatchProc(DispatchProc? dispatchProc, nint userData)
            {
                _dispatch = dispatchProc;
                _userData = userData;
            }

            public UioHookResult Run()
            {
                Raise(new UioHookEvent { Type = EventType.HookEnabled });
                _started.SetResult();
                _stop.Wait();
                Raise(new UioHookEvent { Type = EventType.HookDisabled });
                return UioHookResult.Success;
            }

            public UioHookResult RunKeyboard()
            {
                return Run();
            }

            public UioHookResult RunMouse()
            {
                return Run();
            }

            public UioHookResult Stop()
            {
                _stop.Set();
                return UioHookResult.Success;
            }

            public void Dispose()
            {
                _stop.Dispose();
            }
        }

        private sealed class FakeKeyTextService : IKeyTextService
        {
            public Dictionary<int, string> TextByKey { get; } = new Dictionary<int, string>();

            public List<string> Calls { get; } = new List<string>();

            public string? WhyNot { get; set; }

            public string? Start()
            {
                Calls.Add("start");
                return WhyNot;
            }

            public void Stop()
            {
                Calls.Add("stop");
            }

            public string? Press(int systemKeyCode)
            {
                Calls.Add($"press {systemKeyCode}");
                return TextByKey.GetValueOrDefault(systemKeyCode);
            }

            public void Release(int systemKeyCode)
            {
                Calls.Add($"release {systemKeyCode}");
            }

            public void Click()
            {
                Calls.Add("click");
            }
        }
    }
}
