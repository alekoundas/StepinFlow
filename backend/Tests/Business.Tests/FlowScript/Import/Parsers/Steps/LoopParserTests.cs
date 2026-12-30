using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class LoopParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new LoopParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("Loop <[ Retry ]> 5 times", 5)]
        [InlineData("Loop <[ Retry ]> 1 times", 1)]
        [InlineData("Loop <[ Retry ]> 0 times", 0)]
        public void A_loop_says_its_name_and_how_often(string line, int count)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry", LoopCount = count });
        }

        [Fact]
        public void A_loop_for_ever_has_no_count()
        {
            Read("Loop <[ Retry ]> forever").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry", IsLoopInfinite = true });
        }

        [Theory]
        [InlineData("Break <[ Retry ]> forever", 1, """Unexpected "Break", expected "Loop".""")]
        [InlineData("Loop", 5, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Loop 5 times", 6, """Unexpected "5", expected "<[".""")]
        [InlineData("Loop <[ Retry ]>", 17, """Unexpected end of the line, expected "forever" or a whole number.""")]
        [InlineData("Loop <[ Retry ]> 2.5 times", 18, """Unexpected "2.5", expected "forever" or a whole number.""")]
        [InlineData("Loop <[ Retry ]> 5", 19, """Unexpected end of the line, expected "times".""")]
        [InlineData("Loop <[ Retry ]> 5 times now", 26, """Unexpected "now", expected the end of the line.""")]
        [InlineData("Loop <[ Retry ]> forever 5", 26, """Unexpected "5", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
