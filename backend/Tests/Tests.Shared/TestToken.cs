using Xunit;

namespace Tests.Shared
{
    /// <summary>
    /// The cancellation token of the test going on, imported with <c>using static</c> so a call reads
    /// <c>ExecuteAsync(step, memory, Ct)</c>.
    /// </summary>
    public static class TestToken
    {
        // Never a field: a static one would keep the first test's token for every test after it.
        public static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }
    }
}
