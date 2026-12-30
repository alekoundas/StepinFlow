using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class KeyboardInputWriterTests
    {
        // Typed text has nothing to hold, so what the step was set to before is not written.
        [Theory]
        [InlineData(KeyboardInputTypeEnum.TEXT, null, "{{username}}", "Type            <[ {{username}} ]>")]
        [InlineData(KeyboardInputTypeEnum.TEXT, KeyboardKeyActionTypeEnum.HOLD, "a", "Type            <[ a ]>")]
        [InlineData(null, null, "a", "Type            <[ a ]>")]
        [InlineData(KeyboardInputTypeEnum.COMBINATION, null, "Ctrl+C", "Press           <[ Ctrl+C ]>")]
        [InlineData(KeyboardInputTypeEnum.COMBINATION, KeyboardKeyActionTypeEnum.PRESS, "Ctrl+C", "Press           <[ Ctrl+C ]>")]
        [InlineData(KeyboardInputTypeEnum.COMBINATION, KeyboardKeyActionTypeEnum.HOLD, "Shift", "Press           <[ Shift ]>   hold")]
        [InlineData(KeyboardInputTypeEnum.COMBINATION, KeyboardKeyActionTypeEnum.RELEASE, "Shift", "Press           <[ Shift ]>   release")]
        public void Typed_text_and_pressed_keys_start_with_a_word_of_their_own(KeyboardInputTypeEnum? type, KeyboardKeyActionTypeEnum? action, string text, string line)
        {
            new KeyboardInputWriter(new FlowStep { KeyboardInputType = type, KeyboardKeyActionType = action, KeyboardInputText = text }).Write().ShouldBe(line);
        }
    }
}
