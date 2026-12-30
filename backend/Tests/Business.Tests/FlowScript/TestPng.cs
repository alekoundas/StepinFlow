namespace Business.Tests.FlowScript
{
    /// <summary>
    /// As much of a PNG as an import looks at, its signature, and a number that tells it from others.
    /// </summary>
    public static class TestPng
    {
        public static byte[] Of(byte number)
        {
            return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, number];
        }
    }
}
