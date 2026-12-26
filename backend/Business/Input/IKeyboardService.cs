using Core.Enums.Business;

namespace Business.Input
{
    /// <summary>The keyboard, for every step that uses it.</summary>
    internal interface IKeyboardService
    {
        /// <summary>
        /// Types the text: Windows any character, Linux those the active keyboard layout has.
        /// Null once typed, or stopped, otherwise why didnt type.
        /// </summary>
        string? TypeText(string text, CancellationToken ct);

        /// <summary>Presses the key with the modifiers held around it.</summary>
        void PressCombination(IReadOnlyList<KeyCodeEnum> modifiers, KeyCodeEnum key);

        /// <summary>Puts the keys down in order and leaves them down, for the steps that follow.</summary>
        void HoldKeys(IReadOnlyList<KeyCodeEnum> keys);

        /// <summary>Lets the keys back up, last down first up.</summary>
        void ReleaseKeys(IReadOnlyList<KeyCodeEnum> keys);

        /// <summary> Lets go of every key a step put down and none let go of. </summary>
        void ReleaseHeld();
    }
}
