using Core.Ports;
using Tests.Shared;
using Tests.Shared.Fakes;
using Tests.Shared.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The screenshots the other tests are given have the size and the black edges real ones have.</summary>
    public sealed class FakeScreenshotServiceTests : BaseScreenshotServiceTests
    {
        protected override IScreenshotService Screenshots { get; } = new FakeScreenshotService { Screen = TestPicture.Noise(100, 80) };
    }
}
