using Core.Enums.Business;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>A keyboard that presses nothing on the PC: what it was asked, in order.</summary>
    public sealed class FakeKeyboardPlatform : IKeyboardPlatform
    {
        public List<string> Actions { get; } = new List<string>();

        public void KeyDown(KeyCodeEnum key)
        {
            Actions.Add($"{key} down");
        }

        public void KeyUp(KeyCodeEnum key)
        {
            Actions.Add($"{key} up");
        }

        public string? TypeText(string text, CancellationToken ct)
        {
            Actions.Add($"type {text}");
            return null;
        }
    }
}
