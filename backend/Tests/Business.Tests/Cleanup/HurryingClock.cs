namespace Business.Tests.Cleanup
{
    /// <summary>A second goes by between any two looks at it, so no report comes too soon to be sent.</summary>
    internal sealed class HurryingClock : TimeProvider
    {
        private long _timestamp;

        public override long GetTimestamp()
        {
            _timestamp += TimestampFrequency;
            return _timestamp;
        }
    }
}
