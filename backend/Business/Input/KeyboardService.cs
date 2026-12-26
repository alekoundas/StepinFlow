using Core.Enums.Business;
using Core.Ports;

namespace Business.Input
{
    /// <summary>
    /// Key combinations made of the system's single presses: the order they go in, and which keys a step
    /// left held.
    /// </summary>
    internal sealed class KeyboardService : IKeyboardService
    {
        private readonly IKeyboardPlatform _keyboardPlatform;

        // Buttons held down and wasnt let go of yet, in the order it went down.
        private readonly List<KeyCodeEnum> _heldKeys = new List<KeyCodeEnum>();
        private readonly Lock _heldLock = new Lock();

        public KeyboardService(IKeyboardPlatform keyboardPlatform)
        {
            _keyboardPlatform = keyboardPlatform;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public string? TypeText(string text, CancellationToken ct)
        {
            return _keyboardPlatform.TypeText(text, ct);
        }

        public void PressCombination(IReadOnlyList<KeyCodeEnum> modifiers, KeyCodeEnum key)
        {
            foreach (KeyCodeEnum modifier in modifiers)
                _keyboardPlatform.KeyDown(modifier);

            _keyboardPlatform.KeyDown(key);
            _keyboardPlatform.KeyUp(key);

            // Last down first up, as a hand would: a program may watch the modifiers, not the combination.
            for (int i = modifiers.Count - 1; i >= 0; i--)
                _keyboardPlatform.KeyUp(modifiers[i]);
        }

        public void HoldKeys(IReadOnlyList<KeyCodeEnum> keys)
        {
            foreach (KeyCodeEnum key in keys)
            {
                _keyboardPlatform.KeyDown(key);

                lock (_heldLock)
                    _heldKeys.Add(key);
            }
        }

        public void ReleaseKeys(IReadOnlyList<KeyCodeEnum> keys)
        {
            for (int i = keys.Count - 1; i >= 0; i--)
            {
                _keyboardPlatform.KeyUp(keys[i]);

                lock (_heldLock)
                    _heldKeys.Remove(keys[i]);
            }
        }

        public void ReleaseHeld()
        {
            List<KeyCodeEnum> keys;
            lock (_heldLock)
            {
                keys = _heldKeys.ToList();
                _heldKeys.Clear();
            }

            for (int i = keys.Count - 1; i >= 0; i--)
                _keyboardPlatform.KeyUp(keys[i]);
        }
    }
}
