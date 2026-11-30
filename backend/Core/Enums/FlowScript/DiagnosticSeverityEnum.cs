namespace Core.Enums
{
    /// <summary>
    /// Whether a file can still be imported.
    /// An error stops the replace.
    /// a warning is something somebody should look at.
    /// </summary>
    public enum DiagnosticSeverityEnum
    {
        WARNING,
        ERROR,
    }
}
