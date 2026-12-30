namespace Platform.Linux.Tests
{
    /// <summary>
    /// For tests that write a program and start it. One that another test starts meanwhile still holds the
    /// new file open, and Linux refuses to start a file that is open for writing. And for tests that change
    /// the environment, which every test reads.
    /// </summary>
    [CollectionDefinition(NAME, DisableParallelization = true)]
    public sealed class NonParallelCollection
    {
        public const string NAME = "Non-parallel";
    }
}
