using Core.Enums;
using Core.Enums.Business;
using Core.Models.Business;
using Core.Ports;
using SharpHook;
using SharpHook.Data;
using SharpHook.Providers;
using System.Drawing;

namespace Platform.Shared.Input
{
    /// <summary>
    /// Listens through SharpHook's global hook.
    /// Handlers run on one thread of their own, one at a time, in the order the inputs came.
    /// </summary>
    internal sealed class InputListenerPlatform : IInputListenerPlatform, IDisposable
    {
        private readonly IMousePlatform _mouse;
        private readonly TimeProvider _timeProvider;
        private readonly IGlobalHookProvider _provider;
        private readonly GestureGlobalHook _hook;

        // Wayland's hook gives a press no position: only the screen's stream knows where the pointer is.
        private readonly bool _isPositionFromStream = OperatingSystem.IsLinux();

        // What each key typed, on Linux only: Windows' hook raises it, and Wayland's never does.
        private readonly IKeyTextService? _keyText;

        private volatile bool _isListeningForMouse;

        // The handlers' thread only.
        private KeyCodeEnum? _lastPressedKey;   // The key the next typed character came from.
        private long _lastDragAt;

        public event Action<RecordedInput>? InputHeard;

        public InputListenerPlatform(IMousePlatform mouse, TimeProvider timeProvider, IKeyTextService? keyText = null)
            : this(mouse, timeProvider, keyText, UioHookProvider.Instance)
        {
        }

        /// <summary>For a test, which raises the inputs itself.</summary>
        public InputListenerPlatform(IMousePlatform mouse, TimeProvider timeProvider, IKeyTextService? keyText, IGlobalHookProvider provider)
        {
            _mouse = mouse;
            _timeProvider = timeProvider;
            _keyText = keyText;
            _provider = provider;
            _hook = new GestureGlobalHook(provider);

            _hook.MousePressed += OnMousePressed;
            _hook.MouseReleased += OnMouseReleased;
            _hook.MouseDragged += OnMouseDragged; // Only while a button is down
            _hook.MouseDraggedRelative += OnMouseDragged; // Wayland's, with no position
            _hook.MouseWheel += OnMouseWheel;
            _hook.KeyPressed += OnKeyPressed;
            _hook.KeyTyped += OnKeyTyped;
            _hook.KeyReleased += OnKeyReleased;
        }


        // ================================================================
        // Public methods
        // ================================================================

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

            await using CancellationTokenRegistration stopping = ct.Register(_hook.Stop);
            await _hook.RunAsync();
        }

        public void StartListeningForMouse()
        {
            _mouse.StartFollowingCursor();
            _isListeningForMouse = true;
        }

        public void StopListeningForMouse()
        {
            _isListeningForMouse = false;
            _mouse.StopFollowingCursor();
        }

        public string? StartListeningForText()
        {
            if (_keyText != null)
                return _keyText.Start();

            _provider.KeyTypedEnabled = true;
            return null;
        }

        public void StopListeningForText()
        {
            if (_keyText != null)
                _keyText.Stop();
            else
                _provider.KeyTypedEnabled = false;
        }

        public void HoldBackPresses(IReadOnlyList<PressGesture> gestures)
        {
            _hook.HoldBack(gestures);
        }

        public void Dispose()
        {
            _hook.Dispose();
        }


        // ================================================================
        // Private methods - the mouse
        // ================================================================

        private void OnMousePressed(object? sender, MouseHookEventArgs e)
        {
            if (!_isListeningForMouse)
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

            if (IsHeldBack(e))
            {
                RaiseGesture(e, position.Value);
                return;
            }

            Raise(e, new RecordedInput
            {
                Type = RecordedInputTypeEnum.BUTTON_DOWN,
                PhysicalX = position.Value.X,
                PhysicalY = position.Value.Y,
                CursorButtonType = buttonType,
            });
        }

        private void OnMouseReleased(object? sender, MouseHookEventArgs e)
        {
            if (!_isListeningForMouse || IsHeldBack(e))
                return;

            CursorButtonTypeEnum? buttonType = HookEventMap.Button(e.Data.Button);
            if (buttonType == null)
                return;

            Point? position = PositionOf(e.Data.X, e.Data.Y, out string why);
            if (position == null)
            {
                Console.Error.WriteLine("[Input] A release is dropped: " + why);
                return;
            }

            Raise(e, new RecordedInput
            {
                Type = RecordedInputTypeEnum.BUTTON_UP,
                PhysicalX = position.Value.X,
                PhysicalY = position.Value.Y,
                CursorButtonType = buttonType,
            });
        }

        private void OnMouseDragged(object? sender, MouseHookEventArgs e)
        {
            if (!_isListeningForMouse)
                return;

            // As often as the overlay can redraw.
            long now = _timeProvider.GetTimestamp();
            if (_timeProvider.GetElapsedTime(_lastDragAt, now) < TimeSpan.FromMilliseconds(16))
                return;

            _lastDragAt = now;

            // Dropped quietly: a drag comes up to sixty times a second.
            Point? position = PositionOf(e.Data.X, e.Data.Y, out string _);
            if (position == null)
                return;

            Raise(e, new RecordedInput
            {
                Type = RecordedInputTypeEnum.CURSOR_DRAG,
                PhysicalX = position.Value.X,
                PhysicalY = position.Value.Y,
            });
        }

        private void OnMouseWheel(object? sender, MouseWheelHookEventArgs e)
        {
            if (!_isListeningForMouse)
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

            Raise(e, new RecordedInput
            {
                Type = RecordedInputTypeEnum.CURSOR_SCROLL,
                PhysicalX = position.Value.X,
                PhysicalY = position.Value.Y,
                ScrollDirection = HookEventMap.ScrollDirection(rotation, isHorizontal),
                ScrollRotation = Math.Abs(rotation),
                ScrollUnitsPerNotch = UnitsPerNotch(e.Data, isHorizontal),
            });
        }

        // Where a mouse event happened, in physical pixels: where the hook says, or on Wayland, where
        // it says nothing, where the cursor is.
        private Point? PositionOf(int x, int y, out string why)
        {
            why = string.Empty;
            if (!_isPositionFromStream)
                return new Point(x, y);

            return CursorPosition(out why);
        }

        // Null, with why, where nothing knows, as on Linux with desktop control off. The input is then dropped.
        private Point? CursorPosition(out string why)
        {
            why = string.Empty;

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
        // Private methods - the keyboard
        // ================================================================

        private void OnKeyPressed(object? sender, KeyboardHookEventArgs e)
        {
            KeyCodeEnum key = HookEventMap.Key(e.Data.KeyCode);
            _lastPressedKey = key;

            if (IsHeldBack(e))
            {
                Point? position = CursorPosition(out string why);
                if (position == null)
                    Console.Error.WriteLine("[Input] A gesture is dropped: " + why);
                else
                    RaiseGesture(e, position.Value);

                // The application got it on Linux, so the next key is typed after it.
                _keyText?.Press(e.Data.RawCode);
                return;
            }

            Raise(e, new RecordedInput
            {
                Type = RecordedInputTypeEnum.KEY_DOWN,
                KeyCode = key,
                KeyChar = e.Data.KeyCode.ToString(),   // SharpHook enum name is already readable
            });

            string? typed = _keyText?.Press(e.Data.RawCode);
            if (typed == null)
                return;

            Raise(e, new RecordedInput
            {
                Type = RecordedInputTypeEnum.KEY_TYPED,
                KeyCode = key,
                TypedCharacter = typed,
            });
        }

        // Raised right after the key-down it came from, and recorded as its own input with that key,
        // so nothing already raised changes. A character outside the basic range arrives as two.
        private void OnKeyTyped(object? sender, KeyboardHookEventArgs e)
        {
            Raise(e, new RecordedInput
            {
                Type = RecordedInputTypeEnum.KEY_TYPED,
                KeyCode = _lastPressedKey,
                TypedCharacter = e.Data.KeyChar.ToString(),
            });
        }

        private void OnKeyReleased(object? sender, KeyboardHookEventArgs e)
        {
            _keyText?.Release(e.Data.RawCode);

            if (IsHeldBack(e))
                return;

            Raise(e, new RecordedInput
            {
                Type = RecordedInputTypeEnum.KEY_UP,
                KeyCode = HookEventMap.Key(e.Data.KeyCode),
                KeyChar = e.Data.KeyCode.ToString(),
            });
        }


        // ================================================================
        // Private methods - both
        // ================================================================

        // A gesture's press or its release.
        private static bool IsHeldBack(HookEventArgs e)
        {
            return (e.RawEvent.Mask & EventMask.SuppressEvent) != EventMask.None;
        }

        private void RaiseGesture(HookEventArgs e, Point position)
        {
            // None once the recording has paused or stopped meanwhile.
            RecordingGestureEnum? gesture = _hook.GestureOf(e.RawEvent);
            if (gesture == null)
                return;

            Raise(e, new RecordedInput
            {
                Type = RecordedInputTypeEnum.GESTURE,
                PhysicalX = position.X,
                PhysicalY = position.Y,
                Gesture = gesture,
            });
        }

        private void Raise(HookEventArgs e, RecordedInput input)
        {
            input.CreatedOn = _timeProvider.GetLocalNow().DateTime;
            input.IsSimulated = e.IsEventSimulated;

            InputHeard?.Invoke(input);
        }
    }
}
