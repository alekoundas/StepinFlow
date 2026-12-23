using Core.Ports;
using Core.Enums;
using Core.Enums.Business;
using Core.Models.Business;
using SharpHook;
using SharpHook.Data;
using SharpHook.Providers;
using System.Drawing;

namespace Platform.Shared.Input
{
    /// <summary>
    /// SharpHook. Handlers run on one thread of their own, one at a time, in the order the
    /// inputs were raised, so the hook is never held up and the recording keeps their order.
    /// 
    /// 
    /// RecordedInput is raised on every event and published to broadcast.
    /// </summary>
    public sealed class InputRecordService : IInputRecordService, IDisposable
    {
        private readonly IGlobalHookProvider _provider;
        private readonly GestureGlobalHook _hook;

        // Wayland's hook gives a press no position: only the screen's stream knows where the pointer is.
        private readonly bool _isPositionFromStream = OperatingSystem.IsLinux();

        // What each key typed, on Linux only: Windows' hook raises it, and Wayland's never does.
        private readonly IKeyTextService? _keyText;

        // The key the next typed character came from.
        private KeyCodeEnum? _lastPressedKey;

        // The gesture each held back button was pressed as, until its release. The handlers' thread only.
        private readonly Dictionary<CursorButtonTypeEnum, RecordingGestureEnum> _gestureByButton = new Dictionary<CursorButtonTypeEnum, RecordingGestureEnum>();

        /// <summary>
        /// Raised for every recorded input while any mode is active.
        ///
        /// An event rather than a queue: a queue here would have to outlive every session and
        /// belong to nobody, so it would fill whenever no recording was running and hand its
        /// backlog to whoever read it next. A subscriber that only exists for the length of a
        /// session cannot inherit anything.
        ///
        /// Handlers run on the hook's event thread, one at a time, so a subscriber must return
        /// immediately: every input after it waits.
        /// </summary>
        public event Action<RecordedInput>? ActionRecorded;

        /// <summary>
        /// Every key a person presses or lets go, recording or not, while something listens. The
        /// hook marks what SendInput injected - a flow's own presses - as simulated, and those are
        /// left out.
        /// </summary>
        public event Action<RecordedInput>? PersonKeyChanged;

        // How many listen for a person's keys. Nothing is raised at 0.
        private int _keyListeners;

        // Recording mode. Handlers stay subscribed for the whole process lifetime and gate on this
        // instead: subscribing and unsubscribing per session drifted out of balance and left
        // duplicate handlers attached. 0 = not recording.
        private const int ModeNone = 0;
        private const int ModeAll = 1;
        private const int ModeOverlay = 2;
        private const int ModePointCapture = 3;
        private const int ModeHotkey = 4;
        private int _recordingMode = ModeNone;

        // Throttling events.
        private long _lastDragBroadcastTicks;
        private static readonly long DragThrottleTicks = TimeSpan.FromMilliseconds(16).Ticks;

        private readonly IIpcBroadcastService _broadcastService;
        private readonly IMousePlatform _mouse;
        private readonly TimeProvider _timeProvider;

        public InputRecordService(IIpcBroadcastService broadcastService, IMousePlatform mouse, TimeProvider timeProvider, IKeyTextService? keyText = null)
            : this(broadcastService, mouse, timeProvider, keyText, UioHookProvider.Instance)
        {
        }

        /// <summary>For a test, which raises the keys itself.</summary>
        public InputRecordService(IIpcBroadcastService broadcastService, IMousePlatform mouse, TimeProvider timeProvider, IKeyTextService? keyText, IGlobalHookProvider provider)
        {
            _broadcastService = broadcastService;
            _mouse = mouse;
            _timeProvider = timeProvider;
            _keyText = keyText;
            _provider = provider;
            _hook = new GestureGlobalHook(provider);

            _hook.MouseReleased += OnMouseReleased;
            _hook.MousePressed += OnMousePressed;
            _hook.MouseDragged += OnMouseDragged; // Only captures new cursor location when btn is pressed
            _hook.MouseDraggedRelative += OnMouseDragged; // Wayland's, with no position
            _hook.MouseMoved += OnMouseMoved;
            _hook.MouseWheel += OnMouseWheel;
            _hook.KeyPressed += OnKeyPressed;
            _hook.KeyTyped += OnKeyTyped;
            _hook.KeyReleased += OnKeyReleased;
        }

        // Broadcast events to specific type or no broadcast at all.
        private BroadcastTypeEnum? BroadcastType => Volatile.Read(ref _recordingMode) switch
        {
            ModeOverlay => BroadcastTypeEnum.OVERLAY_MOUSE_EVENT,
            ModePointCapture => BroadcastTypeEnum.POINT_CAPTURE_EVENT,
            ModeHotkey => BroadcastTypeEnum.HOTKEY_CAPTURE_EVENT,
            _ => null,
        };

        private bool IsRecording => Volatile.Read(ref _recordingMode) != ModeNone;

        private bool IsListeningForKeys
        {
            get { return Volatile.Read(ref _keyListeners) > 0; }
        }


        // ================================================================
        // Global methods
        // ================================================================

        /// <summary>
        /// Runs the hook until it is cancelled, and it can run again after: from launch on Windows,
        /// and on Linux while input monitoring is on. Throws why when the hook cannot start.
        /// </summary>
        public async Task StartGlobalHookAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
                return;

            // Wayland gives a program no hook, so on Linux it reads the input devices through
            // libinput. Chosen before SharpHook loads a backend, which then stays for the process.
            if (OperatingSystem.IsLinux() && _provider is ILinuxBackendProvider backends && backends.GetLoadedLinuxBackend() == LinuxBackend.None)
            {
                UioHookResult chosen = backends.SetLinuxMode(LinuxMode.Wayland);
                if (chosen != UioHookResult.Success)
                    Console.Error.WriteLine($"[Input] SharpHook keeps its own choice of backend: {chosen}");
            }

            // Off by default since SharpHook 8, and a recording keeps each typed character.
            _provider.KeyTypedEnabled = true;

            await using CancellationTokenRegistration stopping = ct.Register(_hook.Stop);
            await _hook.RunAsync();
        }


        // ================================================================
        // Public methods
        // ================================================================
        public Task<string?> StartRecordingAllAsync()
        {
            // Without it every letter would be kept as the key it is, a password's too.
            string? whyNot = _keyText?.Start();
            if (whyNot != null)
                return Task.FromResult<string?>(whyNot);

            if (StartRecording(ModeAll))
                return Task.FromResult<string?>(null);

            _keyText?.Stop();
            return Task.FromResult<string?>("Input is being captured for something else. Close it and start again.");
        }

        public Task<bool> StopRecordingAllAsync()
        {
            _hook.HoldBack([]);

            bool isStopped = StopRecording(ModeAll);
            if (isStopped)
                _keyText?.Stop();

            return Task.FromResult(isStopped);
        }

        public void HoldBackPresses(IReadOnlyList<PressGesture> gestures)
        {
            _hook.HoldBack(gestures);
        }

        public void StartListeningForKeys()
        {
            Interlocked.Increment(ref _keyListeners);
        }

        public void StopListeningForKeys()
        {
            Interlocked.Decrement(ref _keyListeners);
        }

        public Task<bool> StartRecordingOverlayAsync() => Task.FromResult(StartRecording(ModeOverlay));
        public Task<bool> StopRecordingOverlayAsync() => Task.FromResult(StopRecording(ModeOverlay));
        public Task<bool> StartRecordingPointCaptureAsync() => Task.FromResult(StartRecording(ModePointCapture));
        public Task<bool> StopRecordingPointCaptureAsync() => Task.FromResult(StopRecording(ModePointCapture));
        public Task<bool> StartRecordingHotkeyAsync() => Task.FromResult(StartRecording(ModeHotkey));
        public Task<bool> StopRecordingHotkeyAsync() => Task.FromResult(StopRecording(ModeHotkey));


        // ================================================================
        // Private methods
        // ================================================================

        // Idempotent for the same mode. Stopping is fire and forget from the caller's side, so a
        // reopen can reach us before the previous stop did; refusing that would leave the new
        // session with no events at all. Every mode follows the cursor, so a press is placed where
        // it happened; the capture F3 starts wants the screen as it is now, too.
        private bool StartRecording(int mode)
        {
            int previousMode = Interlocked.CompareExchange(ref _recordingMode, mode, ModeNone);
            if (previousMode == ModeNone)
                _mouse.StartFollowingCursor();

            return previousMode == ModeNone || previousMode == mode;
        }

        // Only the mode that started a recording may stop it, so an overlay stop can never leave
        // an "all" recording half torn down.

        private bool StopRecording(int mode)
        {
            bool isStopped = Interlocked.CompareExchange(ref _recordingMode, ModeNone, mode) == mode;
            if (isStopped)
                _mouse.StopFollowingCursor();

            return isStopped;
        }

        // Where a mouse event happened, in physical pixels: where the hook says, or on Wayland, where
        // it says nothing, where the screen's stream last showed the pointer. Null, with why, where
        // nothing knows, as with desktop control off; the event is then dropped.
        private Point? PositionOf(int x, int y, out string why)
        {
            why = string.Empty;
            if (!_isPositionFromStream)
                return new Point(x, y);

            try
            {
                return _mouse.CursorPosition();
            }
            catch (InvalidOperationException ex)
            {
                why = ex.Message;
                return null;
            }
        }

        private void Publish(RecordedInput recordedInput)
        {
            recordedInput.CreatedOn = _timeProvider.GetLocalNow().DateTime;

            ActionRecorded?.Invoke(recordedInput);

            BroadcastTypeEnum? broadcastType = BroadcastType;
            if (broadcastType != null)
                _ = _broadcastService.SendAsync(broadcastType.Value, recordedInput).AsTask();
        }

        // Returns true at most once per throttle window.
        private static bool TryPassThrottle(ref long lastTicks, long throttleTicks, long nowTicks)
        {
            long now = nowTicks;
            long last = Interlocked.Read(ref lastTicks);

            if (now - last < throttleTicks)
                return false;

            return Interlocked.CompareExchange(ref lastTicks, now, last) == last;
        }

        private void OnMousePressed(object? sender, MouseHookEventArgs e)
        {
            if (!IsRecording)
                return;

            _keyText?.Click();

            CursorButtonTypeEnum? buttonType = HookEventMap.Button(e.Data.Button);
            if (buttonType == null)
                return;

            Point? position = PositionOf(e.Data.X, e.Data.Y, out string why);
            if (position == null)
            {
                Console.Error.WriteLine("[Input] A press is dropped: " + why);
                return;
            }

            // Held back by the hook, so the application never got it.
            RecordingGestureEnum? gesture = null;
            if ((e.RawEvent.Mask & EventMask.SuppressEvent) != EventMask.None)
                gesture = _hook.Match(e.RawEvent.Mask, e.Data.Button);

            if (gesture != null)
                _gestureByButton[buttonType.Value] = gesture.Value;

            Publish(new RecordedInput
            {
                Type = RecordedInputTypeEnum.BUTTON_DOWN,
                PhysicalX = position.Value.X,
                PhysicalY = position.Value.Y,
                CursorButtonType = buttonType,
                Gesture = gesture,
            });
        }

        private void OnMouseReleased(object? sender, MouseHookEventArgs e)
        {
            if (!IsRecording)
                return;

            CursorButtonTypeEnum? buttonType = HookEventMap.Button(e.Data.Button);
            if (buttonType == null)
                return;

            RecordingGestureEnum? gesture = null;
            if (_gestureByButton.Remove(buttonType.Value, out RecordingGestureEnum pressedAs))
                gesture = pressedAs;

            Point? position = PositionOf(e.Data.X, e.Data.Y, out string why);
            if (position == null)
            {
                Console.Error.WriteLine("[Input] A release is dropped: " + why);
                return;
            }

            Publish(new RecordedInput
            {
                Type = RecordedInputTypeEnum.BUTTON_UP,
                PhysicalX = position.Value.X,
                PhysicalY = position.Value.Y,
                CursorButtonType = buttonType,
                Gesture = gesture,
            });
        }

        private void OnMouseDragged(object? sender, MouseHookEventArgs e)
        {
            if (!IsRecording)
                return;

            if (!TryPassThrottle(ref _lastDragBroadcastTicks, DragThrottleTicks, _timeProvider.GetUtcNow().UtcDateTime.Ticks))
                return;

            // Dropped quietly: a drag comes up to sixty times a second.
            Point? position = PositionOf(e.Data.X, e.Data.Y, out string _);
            if (position == null)
                return;

            Publish(new RecordedInput
            {
                Type = RecordedInputTypeEnum.CURSOR_DRAG,
                PhysicalX = position.Value.X,
                PhysicalY = position.Value.Y,
                CursorButtonType = null,
            });
        }

        private void OnMouseMoved(object? sender, MouseHookEventArgs e)
        {
            // Nothing consumes a free moving cursor. The overlay only cares about drags, and a
            // recording wants actions: at 16ms a two minute session is ~8000 events that would
            // push the real ones out of a DropOldest channel.
        }

        private void OnMouseWheel(object? sender, MouseWheelHookEventArgs e)
        {
            if (!IsRecording)
                return;

            // Signed wheel units, positive up or left.
            int rotation = e.Data.Rotation;
            if (rotation == 0)
                return;

            bool isHorizontal = e.Data.Direction == MouseWheelScrollDirection.Horizontal;
            Point? position = PositionOf(e.Data.X, e.Data.Y, out string why);
            if (position == null)
            {
                Console.Error.WriteLine("[Input] A scroll is dropped: " + why);
                return;
            }

            Publish(new RecordedInput
            {
                Type = RecordedInputTypeEnum.CURSOR_SCROLL,
                PhysicalX = position.Value.X,
                PhysicalY = position.Value.Y,
                ScrollDirection = HookEventMap.ScrollDirection(rotation, isHorizontal),
                ScrollRotation = Math.Abs(rotation),
                ScrollUnitsPerNotch = UnitsPerNotch(e.Data, isHorizontal),
            });
        }

        private void OnKeyPressed(object? sender, KeyboardHookEventArgs e)
        {
            _lastPressedKey = null;

            if (IsListeningForKeys && !e.IsEventSimulated)
                PersonKeyChanged?.Invoke(new RecordedInput { Type = RecordedInputTypeEnum.KEY_DOWN, KeyChar = e.Data.KeyCode.ToString() });

            if (!IsRecording)
                return;

            KeyCodeEnum key = HookEventMap.Key(e.Data.KeyCode);
            _lastPressedKey = key;

            Publish(new RecordedInput
            {
                Type = RecordedInputTypeEnum.KEY_DOWN,
                KeyCode = key,
                KeyChar = e.Data.KeyCode.ToString(),   // SharpHook enum name is already readable
            });

            string? typed = _keyText?.Press(e.Data.RawCode);
            if (typed == null)
                return;

            Publish(new RecordedInput
            {
                Type = RecordedInputTypeEnum.KEY_TYPED,
                KeyCode = key,
                TypedCharacter = typed,
            });
        }

        // Raised right after the key-down it came from, and recorded as its own input with that key,
        // so nothing already published changes. A character outside the basic range arrives as two.
        private void OnKeyTyped(object? sender, KeyboardHookEventArgs e)
        {
            if (!IsRecording || _lastPressedKey == null)
                return;

            Publish(new RecordedInput
            {
                Type = RecordedInputTypeEnum.KEY_TYPED,
                KeyCode = _lastPressedKey,
                TypedCharacter = e.Data.KeyChar.ToString(),
            });
        }

        private void OnKeyReleased(object? sender, KeyboardHookEventArgs e)
        {
            if (IsListeningForKeys && !e.IsEventSimulated)
                PersonKeyChanged?.Invoke(new RecordedInput { Type = RecordedInputTypeEnum.KEY_UP, KeyChar = e.Data.KeyCode.ToString() });

            if (!IsRecording)
                return;

            _keyText?.Release(e.Data.RawCode);

            Publish(new RecordedInput
            {
                Type = RecordedInputTypeEnum.KEY_UP,
                KeyCode = HookEventMap.Key(e.Data.KeyCode),
                KeyChar = e.Data.KeyCode.ToString(),
                //Modifiers = MapModifiers(e.Data.RawModifiers),
            });
        }

        // The hook multiplies a line-by-line turn by the lines (or characters sideways) a notch
        // scrolls in the Windows mouse options, so one notch is 360 units at the default of 3.
        private int UnitsPerNotch(MouseWheelEventData data, bool isHorizontal)
        {
            if (data.Type == MouseWheelScrollType.BlockScroll)
                return data.Delta;

            uint scrollPerNotch = _mouse.ScrollPerNotch(isHorizontal);

            return data.Delta * (int)Math.Max(scrollPerNotch, 1);
        }



        // ================================================================
        // Dispose
        // ================================================================
        public void Dispose()
        {
            _hook.Dispose();
        }
    }
}
