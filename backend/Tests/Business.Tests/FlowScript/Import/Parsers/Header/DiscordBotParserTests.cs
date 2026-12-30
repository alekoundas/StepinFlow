using Business.FlowScript.Import.Parsers.Header;
using Business.FlowScript.Models;

namespace Business.Tests.FlowScript.Import.Parsers.Header
{
    public sealed class DiscordBotParserTests
    {
        private static DiscordBotReference Read(string line)
        {
            return new DiscordBotParser(TestLine.Tokens(line)).Parse();
        }

        [Fact]
        public void A_bot_is_its_name_alone()
        {
            Read("<[ Alerts ]>").ShouldBeEquivalentTo(new DiscordBotReference { Name = "Alerts" });
        }

        // The webhook is a credential, and no file has a word for it.
        [Theory]
        [InlineData("Alerts", 1, """Unexpected "Alerts", expected "<[".""")]
        [InlineData("<[ Alerts", 10, """Unexpected end of the line, expected "]>".""")]
        [InlineData("<[ Alerts ]> webhook", 14, """Unexpected "webhook", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
