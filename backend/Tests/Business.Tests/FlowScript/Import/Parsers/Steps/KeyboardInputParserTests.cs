using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class KeyboardInputParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new KeyboardInputParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("Press <[ Ctrl+C ]>", "Ctrl+C", KeyboardKeyActionTypeEnum.PRESS)]
        [InlineData("Press <[ Shift ]> hold", "Shift", KeyboardKeyActionTypeEnum.HOLD)]
        [InlineData("Press <[ Shift ]> release", "Shift", KeyboardKeyActionTypeEnum.RELEASE)]
        [InlineData("Press <[  ]>", "", KeyboardKeyActionTypeEnum.PRESS)]
        public void Keys_are_pressed_unless_the_line_holds_or_releases_them(string line, string keys, KeyboardKeyActionTypeEnum action)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputType = KeyboardInputTypeEnum.COMBINATION, KeyboardInputText = keys, KeyboardKeyActionType = action });
        }

        [Theory]
        [InlineData("Type <[ {{username}} ]>", "{{username}}")]
        [InlineData("Type <[ hold ]>", "hold")]
        [InlineData("Type <[  ]>", "")]
        public void Typed_text_is_only_its_text(string line, string text)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputType = KeyboardInputTypeEnum.TEXT, KeyboardInputText = text });
        }

        [Theory]
        [InlineData("Wait <[ Ctrl ]>", 1, """Unexpected "Wait", expected "Press" or "Type".""")]
        [InlineData("Hold <[ Ctrl ]>", 1, """Unexpected "Hold", expected "Press" or "Type".""")]
        [InlineData("Press", 6, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Press Ctrl+C", 7, """Unexpected "Ctrl+C", expected "<[".""")]
        [InlineData("Press <[ Ctrl ]> double", 18, """Unexpected "double", expected "hold", "release" or the end of the line.""")]
        [InlineData("Press <[ Ctrl ]> hold release", 23, """Unexpected "release", expected the end of the line.""")]
        [InlineData("Type <[ hello ]> hold", 18, """Unexpected "hold", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
