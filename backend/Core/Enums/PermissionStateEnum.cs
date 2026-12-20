namespace Core.Enums
{
    // Where a system permission stands: desktop control, input monitoring, window control or browser tabs.
    public enum PermissionStateEnum
    {
        GRANTED,         // Always on Windows.
        NOT_GRANTED,     // Not yet, or no longer: Home's card requests it.
        WAITING,         // The desktop's dialog or its password dialog is up, or it is being changed.
        SIGN_OUT_NEEDED, // Granted, and on from the next sign-in. Only window control.
        UNSUPPORTED,     // Not on this desktop. The message says why.
    }
}
