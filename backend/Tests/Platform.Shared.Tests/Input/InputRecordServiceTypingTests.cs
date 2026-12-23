using System.Drawing;
using System.Threading.Channels;
using Core.Enums;
using Core.Enums.Business;
using Core.Models.Business;
using Core.Ports;
using Platform.Shared.Input;
using SharpHook.Data;
using SharpHook.Providers;

namespace Platform.Shared.Tests.Input
{
    /// <summary>
    /// Linux's hook says which key went down and not what it typed, so a recording asks the key text
    /// service and publishes the answer right after the key. The test raises the keys: no hook listens.
    /// </summary>
    public sealed class InputRecordServiceTypingTests : IAsyncLifetime
    {
        private const ushort E_KEY = 18;
        private const ushort ENTER_KEY = 28;
        private const ushort RIGHT_ALT = 100;

        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(5);

        private readonly FakeHook _hook = new FakeHook();
        private readonly FakeKeyTextService _keyText = new FakeKeyTextService();
        private readonly CancellationTokenSource _stopping = new CancellationTokenSource();
        private readonly Channel<RecordedInput> _heard = Channel.CreateUnbounded<RecordedInput>();
        private readonly InputRecordService _service;
        private Task _listening = Task.CompletedTask;

        public InputRecordServiceTypingTests()
        {
            _service = new InputRecordService(new SilentBroadcastService(), new SilentMouseService(), TimeProvider.System, _keyText, _hook);
            _service.ActionRecorded += x => _heard.Writer.TryWrite(x);
        }

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        public async ValueTask InitializeAsync()
        {
            _listening = _service.StartGlobalHookAsync(_stopping.Token);
            await _hook.Started.WaitAsync(LONG_ENOUGH, Ct);
        }

        public async ValueTask DisposeAsync()
        {
            await _stopping.CancelAsync();
            await _listening.WaitAsync(LONG_ENOUGH, CancellationToken.None);

            _service.Dispose();
            _hook.Dispose();
            _stopping.Dispose();
        }

        [Fact]
        public async Task What_a_key_typed_comes_right_after_it()
        {
            _keyText.TextByKey[E_KEY] = "ε";
            (await _service.StartRecordingAllAsync()).ShouldBeNull();

            _hook.Key(EventType.KeyPressed, KeyCode.VcE, E_KEY);
            _hook.Key(EventType.KeyReleased, KeyCode.VcE, E_KEY);

            (await HeardAsync(3)).ShouldBe(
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
            await _service.StartRecordingAllAsync();

            _hook.Key(EventType.KeyPressed, KeyCode.VcRightAlt, RIGHT_ALT);
            _hook.Key(EventType.KeyReleased, KeyCode.VcRightAlt, RIGHT_ALT);

            (await HeardAsync(3)).ShouldBe(
            [
                (RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.RightAlt, null),
                (RecordedInputTypeEnum.KEY_TYPED, KeyCodeEnum.RightAlt, ""),
                (RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.RightAlt, null),
            ]);
        }

        [Fact]
        public async Task A_key_that_types_no_text_is_only_pressed()
        {
            await _service.StartRecordingAllAsync();

            _hook.Key(EventType.KeyPressed, KeyCode.VcEnter, ENTER_KEY);
            _hook.Key(EventType.KeyReleased, KeyCode.VcEnter, ENTER_KEY);

            (await HeardAsync(2)).ShouldBe(
            [
                (RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.Enter, null),
                (RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.Enter, null),
            ]);
        }

        // By the system's own code for each key, in the order they happened.
        [Fact]
        public async Task The_keys_and_the_clicks_reach_the_key_text_service_until_the_stop()
        {
            await _service.StartRecordingAllAsync();

            _hook.Key(EventType.KeyPressed, KeyCode.VcE, E_KEY);
            _hook.Key(EventType.KeyReleased, KeyCode.VcE, E_KEY);
            _hook.Click();
            _hook.Key(EventType.KeyPressed, KeyCode.VcEnter, ENTER_KEY);
            _hook.Key(EventType.KeyReleased, KeyCode.VcEnter, ENTER_KEY);
            await HeardUntilAsync(RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.Enter);

            (await _service.StopRecordingAllAsync()).ShouldBeTrue();
            _keyText.Calls.ShouldBe(["start", "press 18", "release 18", "click", "press 28", "release 28", "stop"]);
        }

        // Kept key by key, a password would stand in the flow as the presses that make it.
        [Fact]
        public async Task A_recording_is_refused_with_why_when_what_is_typed_cannot_be_told()
        {
            _keyText.WhyNot = "What you type cannot be recorded: the desktop did not say.";

            (await _service.StartRecordingAllAsync()).ShouldBe(_keyText.WhyNot);
            (await _service.StopRecordingAllAsync()).ShouldBeFalse();
        }

        [Fact]
        public async Task A_recording_refused_for_another_capture_follows_no_keys()
        {
            await _service.StartRecordingOverlayAsync();

            (await _service.StartRecordingAllAsync()).ShouldBe("Input is being captured for something else. Close it and start again.");
            _keyText.Calls.ShouldBe(["start", "stop"]);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<List<(RecordedInputTypeEnum Type, KeyCodeEnum? Key, string? Typed)>> HeardAsync(int count)
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            timeout.CancelAfter(LONG_ENOUGH);

            List<(RecordedInputTypeEnum, KeyCodeEnum?, string?)> heard = [];
            while (heard.Count < count)
            {
                RecordedInput input = await _heard.Reader.ReadAsync(timeout.Token);
                heard.Add((input.Type, input.KeyCode, input.TypedCharacter));
            }

            return heard;
        }

        private async Task HeardUntilAsync(RecordedInputTypeEnum type, KeyCodeEnum key)
        {
            (RecordedInputTypeEnum Type, KeyCodeEnum? Key, string? Typed) last;
            do
                last = (await HeardAsync(1))[0];
            while (last.Type != type || last.Key != key);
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

            public void Key(EventType type, KeyCode key, ushort systemKeyCode)
            {
                Raise(new UioHookEvent { Type = type, Keyboard = new KeyboardEventData { KeyCode = key, RawCode = systemKeyCode } });
            }

            public void Click()
            {
                Raise(new UioHookEvent { Type = EventType.MousePressed, Mouse = new MouseEventData { Button = MouseButton.Button1 } });
                Raise(new UioHookEvent { Type = EventType.MouseReleased, Mouse = new MouseEventData { Button = MouseButton.Button1 } });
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

            private void Raise(UioHookEvent input)
            {
                _dispatch?.Invoke(ref input, _userData);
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

        private sealed class SilentBroadcastService : IIpcBroadcastService
        {
            public ValueTask SendAsync<T>(BroadcastTypeEnum type, T payload)
            {
                return ValueTask.CompletedTask;
            }
        }

        private sealed class SilentMouseService : IMouseService
        {
            public Point CursorPosition()
            {
                return Point.Empty;
            }

            public bool MoveCursor(int x, int y)
            {
                return true;
            }

            public uint ScrollPerNotch(bool isHorizontal)
            {
                return 0;
            }

            public void StartFollowingCursor()
            {
            }

            public void StopFollowingCursor()
            {
            }
        }
    }
}
