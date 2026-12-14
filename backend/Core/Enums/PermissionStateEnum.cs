namespace Core.Enums
{
    // Where a system permission stands: desktop control or input monitoring.
    public enum PermissionStateEnum
    {
        GRANTED,     // Always on Windows.
        NOT_GRANTED, // Not yet, or no longer: Home's card requests it.
        WAITING,     // The desktop's dialog or its password dialog is up.
        UNSUPPORTED, // Not on this desktop. The message says why.
    }
}
