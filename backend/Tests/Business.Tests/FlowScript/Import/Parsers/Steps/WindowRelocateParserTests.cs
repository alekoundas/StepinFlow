using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class WindowRelocateParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new WindowRelocateParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void A_window_moves_to_the_point_its_line_names()
        {
            Read("Move Window <[ Place ]> <[ Browser ]> to point <[ Origin ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_RELOCATE, Name = "Place", FlowArea = _above.Browser, FlowPoint = _above.Origin });
        }

        [Fact]
        public void A_move_saved_with_nothing_picked_has_neither_window_nor_point()
        {
            Read("Move Window <[ Place ]> <[  ]> to <[  ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_RELOCATE, Name = "Place" });
        }

        [Theory]
        [InlineData("Move <[ Place ]> <[ Browser ]>", 1, """Unexpected "Move", expected "Move Window".""")]
        [InlineData("Move Window <[ Place ]> <[ Browser ]>", 38, """Unexpected end of the line, expected "to".""")]
        [InlineData("Move Window <[ Place ]> <[ Browser ]> to", 41, """Unexpected end of the line, expected "point" or "<[".""")]
        [InlineData("Move Window <[ Place ]> <[ Browser ]> to point <[ Origin ]> now", 61, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
