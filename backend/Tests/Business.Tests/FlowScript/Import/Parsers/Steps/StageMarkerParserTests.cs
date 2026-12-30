using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class StageMarkerParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new StageMarkerParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        // Nothing can follow the name, so it takes no quotes and holds any word.
        [Theory]
        [InlineData("## Sign in", "Sign in")]
        [InlineData("##Sign in", "Sign in")]
        [InlineData("## Wait 800ms <[ to ]> # go", "Wait 800ms <[ to ]> # go")]
        [InlineData("##", "")]
        public void A_stage_is_named_by_the_rest_of_its_line(string line, string name)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.STAGE_MARKER, Name = name });
        }

        [Fact]
        public void A_line_that_starts_with_anything_else_is_refused()
        {
            TestLine.Refusal(() => Read("Sign in")).ShouldBe((1, """Unexpected "Sign", expected "##"."""));
        }

        [Fact]
        public void A_second_text_is_refused()
        {
            TestLine.Refusal(() => new StageMarkerParser(TestLine.TokensWithTextTwice("## Sign in"), _above.Scope).Parse()).ShouldBe((4, """Unexpected "Sign in", expected the end of the line."""));
        }
    }
}
