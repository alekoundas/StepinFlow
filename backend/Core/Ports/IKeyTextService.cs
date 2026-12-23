namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)


    /// <summary>
    /// What each key typed, for a recording whose hook says only which key it was. That is on Linux
    /// alone: Windows' hook says what was typed itself, so nothing implements this there.
    /// </summary>
    public interface IKeyTextService
    {
        /// <summary>Follows the keys from now until the stop. Null, or why what they type cannot be told.</summary>
        string? Start();

        void Stop();

        /// <summary>
        /// What a key typed as it went down, by the system's own code for it. Empty for an accent key or
        /// AltGr, which only shape what the next key types; null for a key that types no text, as Enter
        /// or a letter under Ctrl.
        /// </summary>
        string? Press(int systemKeyCode);

        void Release(int systemKeyCode);

        /// <summary>A mouse press, after which the keys may go to another field, on another layout.</summary>
        void Click();
    }
}
