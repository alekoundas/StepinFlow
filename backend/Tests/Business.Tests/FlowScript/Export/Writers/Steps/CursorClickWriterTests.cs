using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class CursorClickWriterTests
    {
        // A plain left click is nearly every one, so only the others say what they are.
        [Theory]
        [InlineData(null, null, "Click")]
        [InlineData(CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK, "Click")]
        [InlineData(CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.DOUBLE_CLICK, "Click           double")]
        [InlineData(CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.HOLD_CLICK, "Click           hold")]
        [InlineData(CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.RELEASE_CLICK, "Click           release")]
        [InlineData(null, CursorButtonActionTypeEnum.HOLD_CLICK, "Click           hold")]
        [InlineData(CursorButtonTypeEnum.RIGHT_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK, "Click           right")]
        [InlineData(CursorButtonTypeEnum.RIGHT_BUTTON, null, "Click           right")]
        [InlineData(CursorButtonTypeEnum.RIGHT_BUTTON, CursorButtonActionTypeEnum.DOUBLE_CLICK, "Click           right double")]
        [InlineData(CursorButtonTypeEnum.MIDDLE_BUTTON, CursorButtonActionTypeEnum.RELEASE_CLICK, "Click           middle release")]
        public void A_click_says_its_button_and_what_it_does_unless_it_is_a_plain_one(CursorButtonTypeEnum? button, CursorButtonActionTypeEnum? action, string line)
        {
            new CursorClickWriter(new FlowStep { CursorButtonType = button, CursorButtonActionType = action }).Write().ShouldBe(line);
        }
    }
}
