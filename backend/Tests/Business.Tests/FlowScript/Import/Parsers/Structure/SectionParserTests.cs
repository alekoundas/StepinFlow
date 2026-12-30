using Business.FlowScript.Enums;
using Business.FlowScript.Import.Parsers.Structure;

namespace Business.Tests.FlowScript.Import.Parsers.Structure
{
    public sealed class SectionParserTests
    {
        private static ScriptSymbolEnum Read(string line)
        {
            return new SectionParser(TestLine.Tokens(line)).Parse();
        }

        [Fact]
        public void A_section_opens_with_its_heading_alone()
        {
            Read("Description:").ShouldBe(ScriptSymbolEnum.FLOWFIELD_DESCRIPTION);
            Read("Areas:").ShouldBe(ScriptSymbolEnum.AREAS);
            Read("Points:").ShouldBe(ScriptSymbolEnum.POINTS);
            Read("Inputs:").ShouldBe(ScriptSymbolEnum.INPUTS);
            Read("Discord Bots:").ShouldBe(ScriptSymbolEnum.DISCORD_BOTS);
            Read("Templates:").ShouldBe(ScriptSymbolEnum.TEMPLATES);
            Read("Steps:").ShouldBe(ScriptSymbolEnum.STEPS);
        }

        [Theory]
        [InlineData("Kind: automation", 1, """Unexpected "Kind:", expected "Description:", "Areas:", "Points:", "Inputs:", "Discord Bots:", "Templates:" or "Steps:".""")]
        [InlineData("Steps", 1, """Unexpected "Steps", expected "Description:", "Areas:", "Points:", "Inputs:", "Discord Bots:", "Templates:" or "Steps:".""")]
        [InlineData("Steps: Wait 800ms", 8, """Unexpected "Wait", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
