using Core.Catalogs;
using Core.Ports;
using Platform.Linux.Native;

namespace Platform.Linux.Input
{
    /// <summary>
    /// What each key typed, worked out as applications do it, since Wayland's hook does not say: the
    /// desktop's keymap and active layout, the keys held, the locks on, and the locale's compose rules
    /// for an accent key and the letter after it.
    /// </summary>
    internal sealed class KeyTextService : IKeyTextService, IDisposable
    {
        private const string NOT_TOLD = "What you type cannot be recorded: ";

        // The keyboards' lights. The desktop sets them, so they tell a lock whichever key turned it on.
        private const string LIGHTS = "/sys/class/leds";
        private const string CAPS_LOCK = "capslock";
        private const string NUM_LOCK = "numlock";

        // What the AltGr key is on the layouts that have one.
        private const int ISO_LEVEL3_SHIFT = 0xfe03;
        private const int ISO_LEVEL5_SHIFT = 0xfe11;
        private const int MODE_SWITCH = 0xff7e;

        private readonly IActiveLayout _activeLayout;
        private readonly Func<string> _readKeymap;
        private readonly string _composeLocale;
        private readonly string _lights;

        // The keys come on the hook's thread, a start and a stop on a request's.
        private readonly Lock _lock = new Lock();

        // The keys down now, as the keymap numbers them, in the order they went down: a Shift can be
        // another key after Alt than before it.
        private readonly List<int> _held = new List<int>();

        // libxkbcommon's own, 0 while nothing is followed. No compose rules where the locale has none.
        private nint _context;
        private nint _keymap;
        private nint _compose;

        private string _keymapText = string.Empty;
        private int _layout;
        private bool _isCapsLockOn;
        private bool _isNumLockOn;
        private bool _isLayoutKnown;

        public KeyTextService(IActiveLayout activeLayout) : this(activeLayout, KeyboardLayouts.ReadKeymap, KeyboardLayouts.ComposeLocale(), LIGHTS)
        {
        }

        /// <summary>For a test, which brings a keymap and a keyboard's lights of its own.</summary>
        public KeyTextService(IActiveLayout activeLayout, Func<string> readKeymap, string composeLocale, string lights)
        {
            _activeLayout = activeLayout;
            _readKeymap = readKeymap;
            _composeLocale = composeLocale;
            _lights = lights;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public string? Start()
        {
            lock (_lock)
            {
                Free();

                try
                {
                    _context = NativeXkb.NewContext();
                    if (_context == 0)
                        throw new InvalidOperationException(KeyboardLayouts.NO_LIBRARY);

                    _compose = NativeXkb.NewCompose(_context, _composeLocale);
                    ReadLayout();
                    return null;
                }
                catch (InvalidOperationException ex)
                {
                    Free();
                    return NOT_TOLD + ex.Message;
                }
            }
        }

        public void Stop()
        {
            lock (_lock)
                Free();
        }

        public string? Press(int systemKeyCode)
        {
            lock (_lock)
            {
                if (_keymap == 0)
                    return null;

                if (!_isLayoutKnown)
                    ReadLayoutAgain();

                int keycode = systemKeyCode + KeyboardLayouts.EVDEV_OFFSET;
                string? text = Type(keycode);

                // Down already where a second keyboard has the key, too.
                if (!_held.Contains(keycode))
                    _held.Add(keycode);

                // Only such a key can have switched the layout, or a lock.
                if (text == null)
                    _isLayoutKnown = false;

                return text;
            }
        }

        public void Release(int systemKeyCode)
        {
            lock (_lock)
                _held.Remove(systemKeyCode + KeyboardLayouts.EVDEV_OFFSET);
        }

        public void Click()
        {
            lock (_lock)
            {
                _isLayoutKnown = false;

                if (_compose != 0)
                    NativeXkb.ResetCompose(_compose);
            }
        }

        public void Dispose()
        {
            Stop();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private string? Type(int keycode)
        {
            nint state = NativeXkb.NewState(_keymap, _layout, _held, _isCapsLockOn, _isNumLockOn);
            if (state == 0)
                return null;

            try
            {
                int keysym = NativeXkb.StateKeysym(state, keycode);
                if (keysym == ISO_LEVEL3_SHIFT || keysym == ISO_LEVEL5_SHIFT || keysym == MODE_SWITCH)
                    return string.Empty;

                if (NativeXkb.IsShortcut(state))
                    return null;

                if (_compose != 0)
                {
                    string? composed = NativeXkb.Compose(_compose, keysym);
                    if (composed != null)
                        return composed;
                }

                string text = NativeXkb.StateText(state, keycode);
                if (text.Length == 0 || !KeyCatalog.IsText(text))
                    return null;

                return text;
            }
            finally
            {
                NativeXkb.FreeState(state);
            }
        }

        // Throws why the desktop does not say.
        private void ReadLayout()
        {
            string text = _readKeymap();
            if (text != _keymapText)
            {
                nint keymap = NativeXkb.NewKeymap(_context, text);
                if (keymap == 0)
                    throw new InvalidOperationException(KeyboardLayouts.UNREADABLE_KEYMAP);

                if (_keymap != 0)
                    NativeXkb.FreeKeymap(_keymap);

                _keymap = keymap;
                _keymapText = text;
            }

            _layout = KeyboardLayouts.ActiveOf(NativeXkb.LayoutCount(_keymap), _activeLayout);
            _isCapsLockOn = IsLockOn(CAPS_LOCK);
            _isNumLockOn = IsLockOn(NUM_LOCK);
            _isLayoutKnown = true;
        }

        // The recording is under way by now, so the layout before it stays where the desktop does not say.
        private void ReadLayoutAgain()
        {
            try
            {
                ReadLayout();
            }
            catch (InvalidOperationException ex)
            {
                _isLayoutKnown = true;
                Console.Error.WriteLine("[Input] The recording keeps the keyboard layout it had: " + ex.Message);
            }
        }

        // One lit keyboard is enough: the desktop sets them all alike.
        private bool IsLockOn(string name)
        {
            try
            {
                foreach (string light in Directory.EnumerateDirectories(_lights, "*::" + name))
                {
                    if (File.ReadAllText(Path.Combine(light, "brightness")).Trim() != "0")
                        return true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // No keyboard has lights, or one was unplugged just now.
            }

            return false;
        }

        private void Free()
        {
            if (_compose != 0)
                NativeXkb.FreeCompose(_compose);

            if (_keymap != 0)
                NativeXkb.FreeKeymap(_keymap);

            if (_context != 0)
                NativeXkb.FreeContext(_context);

            _compose = 0;
            _keymap = 0;
            _context = 0;
            _keymapText = string.Empty;
            _held.Clear();
        }
    }
}
