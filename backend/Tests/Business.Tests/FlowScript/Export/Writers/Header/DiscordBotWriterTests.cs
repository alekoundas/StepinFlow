using Business.FlowScript.Export.Writers.Header;

namespace Business.Tests.FlowScript.Export.Writers.Header
{
    public sealed class DiscordBotWriterTests
    {
        [Fact]
        public void A_bot_is_its_name_alone()
        {
            new DiscordBotWriter("Night shift").Write().ShouldBe("<[ Night shift ]>");
        }
    }
}
