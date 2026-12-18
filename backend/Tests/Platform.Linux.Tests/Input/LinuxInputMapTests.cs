using Core.Enums;
using Core.Enums.Business;
using Platform.Linux.Input;
using System.Text;

namespace Platform.Linux.Tests.Input
{
    public sealed class LinuxInputMapTests
    {
        [Fact]
        public void Every_key_but_Unknown_has_its_own_code()
        {
            List<KeyCodeEnum> keys = Enum.GetValues<KeyCodeEnum>().Where(x => x != KeyCodeEnum.Unknown).ToList();
            List<int> codes = keys.Select(LinuxInputMap.Key).ToList();

            codes.ShouldNotContain(LinuxInputMap.UNMAPPED);
            codes.Distinct().Count().ShouldBe(keys.Count);
            LinuxInputMap.Key(KeyCodeEnum.Unknown).ShouldBe(LinuxInputMap.UNMAPPED);
        }

        // Spot checks against linux/input-event-codes.h.
        [Theory]
        [InlineData(KeyCodeEnum.Escape, 1)]
        [InlineData(KeyCodeEnum.Num1, 2)]
        [InlineData(KeyCodeEnum.Q, 16)]
        [InlineData(KeyCodeEnum.Enter, 28)]
        [InlineData(KeyCodeEnum.LeftCtrl, 29)]
        [InlineData(KeyCodeEnum.A, 30)]
        [InlineData(KeyCodeEnum.Z, 44)]
        [InlineData(KeyCodeEnum.F12, 88)]
        [InlineData(KeyCodeEnum.Delete, 111)]
        [InlineData(KeyCodeEnum.LeftMeta, 125)]
        [InlineData(KeyCodeEnum.NumpadDecimal, 83)]
        [InlineData(KeyCodeEnum.IntlBackslash, 86)]
        [InlineData(KeyCodeEnum.VolumeUp, 115)]
        [InlineData(KeyCodeEnum.ContextMenu, 127)]
        [InlineData(KeyCodeEnum.LaunchMail, 155)]
        [InlineData(KeyCodeEnum.BrowserBack, 158)]
        [InlineData(KeyCodeEnum.MediaPlayPause, 164)]
        [InlineData(KeyCodeEnum.F13, 183)]
        [InlineData(KeyCodeEnum.F24, 194)]
        public void A_key_is_its_evdev_code(KeyCodeEnum key, int code)
        {
            LinuxInputMap.Key(key).ShouldBe(code);
        }

        [Theory]
        [InlineData(CursorButtonTypeEnum.LEFT_BUTTON, 0x110)]
        [InlineData(CursorButtonTypeEnum.RIGHT_BUTTON, 0x111)]
        [InlineData(CursorButtonTypeEnum.MIDDLE_BUTTON, 0x112)]
        public void A_button_is_its_evdev_code(CursorButtonTypeEnum button, int code)
        {
            LinuxInputMap.Button(button).ShouldBe(code);
        }

        [Theory]
        [InlineData("a", 0x61)]
        [InlineData("A", 0x41)]
        [InlineData("é", 0xe9)]
        [InlineData("ψ", 0x010003c8)]
        [InlineData("😀", 0x0101f600)]
        [InlineData("\n", 0xff0d)]
        [InlineData("\t", 0xff09)]
        public void A_character_is_typed_by_its_keysym(string character, int keysym)
        {
            LinuxInputMap.Keysym(Rune.GetRuneAt(character, 0)).ShouldBe(keysym);
        }

        [Fact]
        public void A_control_character_types_nothing()
        {
            LinuxInputMap.Keysym(new Rune(0x07)).ShouldBe(LinuxInputMap.UNMAPPED);
        }
    }
}
