namespace Core.Enums
{
    // What a window listens to the keyboard and the mouse for.
    public enum InputCaptureEnum
    {
        OVERLAY,    // Drawing an area or a template on the screen
        POINT,      // The next click is the point
        HOTKEY,     // A key combination, a gesture's key, or the F3 that captures a template
    }
}
