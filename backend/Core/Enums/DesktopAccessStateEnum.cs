namespace Core.Enums
{
    // Whether StepinFlow may see the screen and press keys.
    public enum DesktopAccessStateEnum
    {
        GRANTED,     // Always set for Windows.
        NOT_GRANTED, // Not yet, or no longer: the card on Home requests it.
        REQUESTING,  // The desktop's dialog is beeing displayed to the user.
        UNSUPPORTED, // Not on this desktop. message says why.
    }
}
