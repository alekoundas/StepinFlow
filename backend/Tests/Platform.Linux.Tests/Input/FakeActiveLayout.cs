using Platform.Linux.Input;

namespace Platform.Linux.Tests.Input
{
    /// <summary>The desktop where it says which layout is in use.</summary>
    internal sealed class FakeActiveLayout : IActiveLayout
    {
        public int Layout { get; set; }

        /// <summary>Why it does not say. Null where it does.</summary>
        public string? WhyNot { get; set; }

        public int Reads { get; private set; }

        public int Read()
        {
            Reads++;
            if (WhyNot != null)
                throw new InvalidOperationException(WhyNot);

            return Layout;
        }
    }
}
