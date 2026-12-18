using Core.Enums.Business;
using Platform.Windows.Input;
using SharpHook.Data;

namespace Platform.Windows.Tests.Input
{
    public sealed class SharpHookMapTests
    {
        [Fact]
        public void Every_key_but_Unknown_has_its_own_code()
        {
            List<KeyCodeEnum> keys = Enum.GetValues<KeyCodeEnum>().Where(x => x != KeyCodeEnum.Unknown).ToList();
            List<KeyCode> codes = keys.Select(SharpHookMap.Key).ToList();

            codes.ShouldNotContain(KeyCode.VcUndefined);
            codes.Distinct().Count().ShouldBe(keys.Count);
            SharpHookMap.Key(KeyCodeEnum.Unknown).ShouldBe(KeyCode.VcUndefined);
        }

        // Where the names differ, so the member name with the prefix on it would miss.
        [Theory]
        [InlineData(KeyCodeEnum.Num1, KeyCode.Vc1)]
        [InlineData(KeyCodeEnum.Numpad7, KeyCode.VcNumPad7)]
        [InlineData(KeyCodeEnum.NumpadDecimal, KeyCode.VcNumPadDecimal)]
        [InlineData(KeyCodeEnum.ArrowUp, KeyCode.VcUp)]
        [InlineData(KeyCodeEnum.IntlBackslash, KeyCode.VcSection)]
        [InlineData(KeyCodeEnum.MediaPlayPause, KeyCode.VcMediaPlay)]
        [InlineData(KeyCodeEnum.LaunchMail, KeyCode.VcAppMail)]
        [InlineData(KeyCodeEnum.F24, KeyCode.VcF24)]
        [InlineData(KeyCodeEnum.ContextMenu, KeyCode.VcContextMenu)]
        public void A_key_is_SharpHook_s_code_for_it(KeyCodeEnum key, KeyCode code)
        {
            SharpHookMap.Key(key).ShouldBe(code);
        }
    }
}
