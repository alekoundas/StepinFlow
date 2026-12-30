using Core.Ports;
using Tests.Shared.Fakes;
using Tests.Shared.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The reader the other tests are given refuses what StepinFlow's own refuses.</summary>
    public sealed class FakeOcrServiceTests : BaseOcrServiceTests
    {
        protected override IOcrService Ocr { get; } = new FakeOcrService().Reads("Checkout");
    }
}
