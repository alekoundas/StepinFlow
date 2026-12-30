using Business.FlowScript.Export.Writers.Header;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Header
{
    public sealed class FlowIdWriterTests
    {
        [Fact]
        public void An_id_is_written_in_lowercase_with_its_dashes()
        {
            new FlowIdWriter(new Flow { PublicId = Guid.Parse("8F14E45FEA2B4C3F9F1A77F0D2A3B111") }).Write().ShouldBe("Id:      8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111");
        }
    }
}
