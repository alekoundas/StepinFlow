namespace Core.Enums
{
    /// <summary>
    /// What a System Action step asks of the PC. None of them has a result to read or a branch to
    /// take, so the step is always a leaf.
    /// </summary>
    public enum SystemActionTypeEnum
    {
        LOCK_WORKSTATION,
        SLEEP_PC,
        SHUTDOWN_IN,
        CANCEL_SHUTDOWN,
    }
}
