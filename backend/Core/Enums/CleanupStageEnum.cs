namespace Core.Enums
{
    // What a cleanup is working through, in order.
    public enum CleanupStageEnum
    {
        EXECUTIONS, // The deleted executions: their steps, screenshots and rows
        FLOWS,      // The deleted flows: the links to their steps, then their rows
        SPACE,      // The freed pages handed back to the disk
    }
}
