using Business.Input;
using Core.Enums.Business;

namespace Business.Tests.Fakes
{
    /// <summary>The keyboard as a list of what it was told to do, one line each.</summary>
    public sealed class FakeKeyboardService : IKeyboardService
    {
        public List<string> Actions { get; } = new List<string>();

        // Why the keyboard types nothing, as on a Linux desktop whose active layout lacks a character. Null types.
        public string? CannotType { get; set; }

        // Why a held key stays down, as once a Linux desktop has ended the session. Null lets go.
        public string? CannotRelease { get; set; }

        // What a combination does to the window in front - closes its tab, say.
        public Action? OnCombination { get; set; }

        public string? TypeText(string text, CancellationToken ct)
        {
            if (CannotType == null)
                Actions.Add($"type {text}");

            return CannotType;
        }

        public void PressCombination(IReadOnlyList<KeyCodeEnum> modifiers, KeyCodeEnum key)
        {
            Actions.Add($"press {string.Join("+", modifiers.Append(key))}");
            OnCombination?.Invoke();
        }

        public void HoldKeys(IReadOnlyList<KeyCodeEnum> keys)
        {
            Actions.Add($"hold {string.Join("+", keys)}");
        }

        public void ReleaseKeys(IReadOnlyList<KeyCodeEnum> keys)
        {
            Actions.Add($"release {string.Join("+", keys)}");
        }

        public void ReleaseHeld()
        {
            if (CannotRelease != null)
                throw new InvalidOperationException(CannotRelease);

            Actions.Add("release everything held");
        }
    }
}
