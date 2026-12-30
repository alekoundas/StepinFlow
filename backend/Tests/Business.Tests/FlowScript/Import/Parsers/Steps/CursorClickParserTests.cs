using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class CursorClickParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new CursorClickParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("Click", CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK)]
        [InlineData("Click double", CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.DOUBLE_CLICK)]
        [InlineData("Click hold", CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.HOLD_CLICK)]
        [InlineData("Click release", CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.RELEASE_CLICK)]
        [InlineData("Click right", CursorButtonTypeEnum.RIGHT_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK)]
        [InlineData("Click right double", CursorButtonTypeEnum.RIGHT_BUTTON, CursorButtonActionTypeEnum.DOUBLE_CLICK)]
        [InlineData("Click right hold", CursorButtonTypeEnum.RIGHT_BUTTON, CursorButtonActionTypeEnum.HOLD_CLICK)]
        [InlineData("Click right release", CursorButtonTypeEnum.RIGHT_BUTTON, CursorButtonActionTypeEnum.RELEASE_CLICK)]
        [InlineData("Click middle", CursorButtonTypeEnum.MIDDLE_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK)]
        [InlineData("Click middle double", CursorButtonTypeEnum.MIDDLE_BUTTON, CursorButtonActionTypeEnum.DOUBLE_CLICK)]
        [InlineData("Click middle hold", CursorButtonTypeEnum.MIDDLE_BUTTON, CursorButtonActionTypeEnum.HOLD_CLICK)]
        [InlineData("Click middle release", CursorButtonTypeEnum.MIDDLE_BUTTON, CursorButtonActionTypeEnum.RELEASE_CLICK)]
        public void A_click_is_one_left_click_unless_its_line_says_otherwise(string line, CursorButtonTypeEnum button, CursorButtonActionTypeEnum action)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, CursorButtonType = button, CursorButtonActionType = action });
        }

        [Theory]
        [InlineData("Move", 1, """Unexpected "Move", expected "Click".""")]
        [InlineData("Click left", 7, """Unexpected "left", expected "right", "middle", "double", "hold", "release" or the end of the line.""")]
        [InlineData("Click right right", 13, """Unexpected "right", expected "double", "hold", "release" or the end of the line.""")]
        [InlineData("Click double right", 14, """Unexpected "right", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
