using System.Runtime.InteropServices;

namespace Platform.Linux.Tests.Native
{
    /// <summary>The memory C libraries hold, which .NET does not give back for them.</summary>
    internal static class NativeHeap
    {
        [DllImport("libc")]
        private static extern HeapInfo mallinfo2();

        /// <summary>
        /// How many bytes more they hold after this was done so many times. The smallest of five measures
        /// counts: what is kept each time is in every one, what .NET takes for itself is not. The other
        /// tests count in it too, so only those of <see cref="NonParallelCollection"/> may ask.
        /// </summary>
        public static long GrowthOver(int times, Action once)
        {
            long smallest = long.MaxValue;
            for (int measure = 0; measure < 5; measure++)
            {
                long before = Used();
                for (int i = 0; i < times; i++)
                    once();

                smallest = Math.Min(smallest, Used() - before);
            }

            return smallest;
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static long Used()
        {
            HeapInfo info = mallinfo2();
            return (long)(info.InSmallBlocks + info.InLargeBlocks);
        }


        // ================================================================
        // Private types
        // ================================================================

        // Two of the ten numbers malloc.h has in it.
        [StructLayout(LayoutKind.Explicit, Size = 80)]
        private struct HeapInfo
        {
            [FieldOffset(32)]
            public nuint InLargeBlocks;

            [FieldOffset(56)]
            public nuint InSmallBlocks;
        }
    }
}
