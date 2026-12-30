using Business.FlowScript.Export.Writers.Header;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Header
{
    public sealed class FlowNameWriterTests
    {
        [Fact]
        public void A_name_is_written_as_it_is()
        {
            new FlowNameWriter(new Flow { Name = "Login & add to cart (2)" }).Write().ShouldBe("Flow:    Login & add to cart (2)");
        }
    }
}
