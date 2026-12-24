namespace Core.Enums
{
    /// <summary>
    /// A press while recording, of a button or a key, that marks something where the cursor is:
    /// held back from the application where the system lets it, and recorded as what it marks.
    /// </summary>
    public enum RecordingGestureEnum
    {
        CHECK,          // Something to check at that spot
        SUBSTITUTE,     // Something done there instead of a click
    }
}
