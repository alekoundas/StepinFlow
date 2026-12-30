using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class CursorRelocateParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new CursorRelocateParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void A_move_goes_to_the_point_it_names()
        {
            Read("Move to point <[ Origin ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, FlowPoint = _above.Origin });
        }

        [Fact]
        public void A_move_goes_to_what_the_step_it_names_found()
        {
            Read("Move to <[ Read the total ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, FlowStepReference = _above.Total });
        }

        [Fact]
        public void A_move_saved_with_nothing_picked_goes_nowhere()
        {
            Read("Move to <[  ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE });
        }

        [Theory]
        [InlineData("Click to <[  ]>", 1, """Unexpected "Click", expected "Move".""")]
        [InlineData("Move", 5, """Unexpected end of the line, expected "to".""")]
        [InlineData("Move to", 8, """Unexpected end of the line, expected "point" or "<[".""")]
        [InlineData("Move to nowhere", 9, """Unexpected "nowhere", expected "point" or "<[".""")]
        [InlineData("Move to point <[ Origin", 24, """Unexpected end of the line, expected "]>".""")]
        [InlineData("Move to <[  ]> now", 16, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
