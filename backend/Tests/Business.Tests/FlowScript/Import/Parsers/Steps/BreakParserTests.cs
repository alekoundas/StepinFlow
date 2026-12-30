using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class BreakParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new BreakParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void A_break_leaves_the_step_it_names()
        {
            Read("Break out of <[ Read the total ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.BREAK, FlowStepReference = _above.Total });
        }

        [Fact]
        public void A_break_saved_with_nothing_picked_leaves_nothing()
        {
            Read("Break out of <[  ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.BREAK });
        }

        [Theory]
        [InlineData("Loop out of <[  ]>", 1, """Unexpected "Loop", expected "Break".""")]
        [InlineData("Break", 6, """Unexpected end of the line, expected "out of".""")]
        [InlineData("Break out of", 13, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Break out of Retry", 14, """Unexpected "Retry", expected "<[".""")]
        [InlineData("Break out of <[ Retry", 22, """Unexpected end of the line, expected "]>".""")]
        [InlineData("Break out of <[ Read the total ]> now", 35, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
