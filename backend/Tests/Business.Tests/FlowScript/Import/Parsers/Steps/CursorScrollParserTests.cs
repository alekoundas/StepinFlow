using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class CursorScrollParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new CursorScrollParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("Scroll up 3", CursorScrollDirectionTypeEnum.UP, 3)]
        [InlineData("Scroll down 1", CursorScrollDirectionTypeEnum.DOWN, 1)]
        [InlineData("Scroll left 12", CursorScrollDirectionTypeEnum.LEFT, 12)]
        [InlineData("Scroll right 0", CursorScrollDirectionTypeEnum.RIGHT, 0)]
        public void A_scroll_says_which_way_and_how_many_notches(string line, CursorScrollDirectionTypeEnum direction, int notches)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_SCROLL, CursorScrollDirectionType = direction, LoopCount = notches });
        }

        [Theory]
        [InlineData("Click down 3", 1, """Unexpected "Click", expected "Scroll".""")]
        [InlineData("Scroll", 7, """Unexpected end of the line, expected "up", "down", "left" or "right".""")]
        [InlineData("Scroll sideways 3", 8, """Unexpected "sideways", expected "up", "down", "left" or "right".""")]
        [InlineData("Scroll down", 12, "Unexpected end of the line, expected a whole number.")]
        [InlineData("Scroll down 1.5", 13, """Unexpected "1.5", expected a whole number.""")]
        [InlineData("Scroll down 3 times", 15, """Unexpected "times", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
