using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class CursorDragParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new CursorDragParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void A_drag_goes_from_a_point_to_what_a_step_found()
        {
            Read("Drag at point <[ Origin ]> to <[ Read the total ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, FlowPoint = _above.Origin, FlowStepReferenceEnd = _above.Total });
        }

        [Fact]
        public void A_drag_goes_from_what_a_step_found_to_a_point()
        {
            Read("Drag at <[ Read the total ]> to point <[ Origin ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, FlowStepReference = _above.Total, FlowPointEnd = _above.Origin });
        }

        [Fact]
        public void A_drag_saved_with_nothing_picked_has_neither_end()
        {
            Read("Drag at <[  ]> to <[  ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG });
        }

        [Theory]
        [InlineData("Move at <[  ]> to <[  ]>", 1, """Unexpected "Move", expected "Drag".""")]
        [InlineData("Drag", 5, """Unexpected end of the line, expected "at".""")]
        [InlineData("Drag at", 8, """Unexpected end of the line, expected "point" or "<[".""")]
        [InlineData("Drag at point Origin", 15, """Unexpected "Origin", expected "<[".""")]
        [InlineData("Drag at <[  ]>", 15, """Unexpected end of the line, expected "to".""")]
        [InlineData("Drag at <[  ]> to", 18, """Unexpected end of the line, expected "point" or "<[".""")]
        [InlineData("Drag at <[  ]> to <[  ]> now", 26, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
