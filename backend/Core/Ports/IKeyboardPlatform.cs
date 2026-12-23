using Core.Enums.Business;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)


    /// <summary>
    /// The system's keyboard: a key one press at a time, and text as a whole. Business makes the key
    /// combinations of the presses.
    ///
    /// Each system presses its own way: Windows through SharpHook, Linux through the desktop's RemoteDesktop session.
    /// </summary>
    public interface IKeyboardPlatform
    {
        void KeyDown(KeyCodeEnum key);
        void KeyUp(KeyCodeEnum key);

        /// <summary>
        /// Types the text: Windows any character, Linux those the active keyboard layout has. 
        /// Returns Null once typed, or stopped, otherwise why didnt type.
        /// </summary>
        string? TypeText(string text, CancellationToken ct);
    }
}
