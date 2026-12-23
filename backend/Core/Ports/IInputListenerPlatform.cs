using Core.Models.Business;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)


    /// <summary>
    /// Hears the keyboard and the mouse, whatever window is in front.
    /// It only reports what it hears. Business decides who gets it.
    /// </summary>
    public interface IInputListenerPlatform
    {
        /// <summary>
        /// Raised for every key, and for the mouse and the typed text while they are asked for.
        /// Handlers run on the hook's thread and must return at once.
        /// </summary>
        event Action<RecordedInput>? InputHeard;

        /// <summary>
        /// Runs the global hook until it is cancelled, and can run again after.
        /// Throws why when it cannot start.
        /// </summary>
        Task StartGlobalHookAsync(CancellationToken ct);

        /// <summary>Presses, releases, drags and scrolls, each with its place.</summary>
        void StartListeningForMouse();
        void StopListeningForMouse();

        /// <summary>What each key typed, raised right after the key. Null once it is heard, otherwise why not.</summary>
        string? StartListeningForText();
        void StopListeningForText();

        /// <summary>
        /// A press matching one of these is held back from the application, and so is its release.
        /// The press is still raised, with <see cref="RecordedInput.Gesture"/> set. Empty holds nothing back.
        /// On Linux it goes through too.
        /// </summary>
        void HoldBackPresses(IReadOnlyList<PressGesture> gestures);
    }
}
