using Core.Enums;
using Core.Enums.Business;
using Platform.Shared.Input;
using SharpHook.Data;

namespace Platform.Shared.Tests.Input
{
    /// <summary>What the hook hears, named as the rest of StepinFlow names it.</summary>
    public sealed class HookEventMapTests
    {
        [Fact]
        public void Every_key_but_Unknown_is_heard_from_one_code_of_its_own()
        {
            List<KeyCodeEnum> heard = Enum.GetValues<KeyCode>().Distinct().Select(HookEventMap.Key).Where(x => x != KeyCodeEnum.Unknown).ToList();

            heard.ShouldBe(Enum.GetValues<KeyCodeEnum>().Where(x => x != KeyCodeEnum.Unknown), ignoreOrder: true);
        }

        // Where the names differ, as Platform.Windows' SharpHookMap presses them.
        [Theory]
        [InlineData(KeyCode.Vc1, KeyCodeEnum.Num1)]
        [InlineData(KeyCode.VcNumPad7, KeyCodeEnum.Numpad7)]
        [InlineData(KeyCode.VcNumPadDecimal, KeyCodeEnum.NumpadDecimal)]
        [InlineData(KeyCode.VcUp, KeyCodeEnum.ArrowUp)]
        [InlineData(KeyCode.VcLeftControl, KeyCodeEnum.LeftCtrl)]
        [InlineData(KeyCode.VcSection, KeyCodeEnum.IntlBackslash)]
        [InlineData(KeyCode.VcMediaPlay, KeyCodeEnum.MediaPlayPause)]
        [InlineData(KeyCode.VcAppMail, KeyCodeEnum.LaunchMail)]
        [InlineData(KeyCode.VcUndefined, KeyCodeEnum.Unknown)]
        [InlineData(KeyCode.VcSleep, KeyCodeEnum.Unknown)]
        public void A_code_is_the_key_it_stands_for(KeyCode code, KeyCodeEnum key)
        {
            HookEventMap.Key(code).ShouldBe(key);
        }

        [Theory]
        [InlineData(MouseButton.Button1, CursorButtonTypeEnum.LEFT_BUTTON)]
        [InlineData(MouseButton.Button2, CursorButtonTypeEnum.RIGHT_BUTTON)]
        [InlineData(MouseButton.Button3, CursorButtonTypeEnum.MIDDLE_BUTTON)]
        [InlineData(MouseButton.Button4, null)]
        public void Every_button_is_heard_as_itself_and_a_side_button_as_none(MouseButton button, CursorButtonTypeEnum? heard)
        {
            HookEventMap.Button(button).ShouldBe(heard);
        }

        [Theory]
        [InlineData(120, false, CursorScrollDirectionTypeEnum.UP)]
        [InlineData(-120, false, CursorScrollDirectionTypeEnum.DOWN)]
        [InlineData(120, true, CursorScrollDirectionTypeEnum.LEFT)]
        [InlineData(-120, true, CursorScrollDirectionTypeEnum.RIGHT)]
        public void A_notch_is_heard_the_way_it_turned(int rotation, bool isHorizontal, CursorScrollDirectionTypeEnum direction)
        {
            HookEventMap.ScrollDirection(rotation, isHorizontal).ShouldBe(direction);
        }
    }
}
