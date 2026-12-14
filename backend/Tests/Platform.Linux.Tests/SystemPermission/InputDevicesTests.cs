using Platform.Linux.SystemPermission.Input;

namespace Platform.Linux.Tests.SystemPermission
{
    // The key bitmaps are as sysfs writes them in capabilities/key, the lowest word last.
    public sealed class InputDevicesTests
    {
        [Theory]
        [InlineData("fffffffffffffffe")]
        [InlineData("402000000 3803078f800d001 feffffdfffefffff fffffffffffffffe")]
        [InlineData("ffffffff fffffffe")]
        public void A_keyboard_has_every_key_from_Esc_to_D(string keys)
        {
            InputDevices.IsFullKeyboard(keys).ShouldBeTrue();
        }

        [Theory]
        [InlineData("1f0000 0 0 0 0")]          // A mouse: buttons only.
        [InlineData("10000000000000 0")]        // The power button.
        [InlineData("7fdb000000000000 0 0 0 0")] // A gamepad.
        [InlineData("3e000b00000000 0 0 0")]    // Only keys far up the list, as a media remote has.
        [InlineData("fffffffffffff000")]        // Some keys, not Esc to D.
        [InlineData("")]
        [InlineData("not hexadecimal")]
        public void Anything_else_is_not_a_keyboard(string keys)
        {
            InputDevices.IsFullKeyboard(keys).ShouldBeFalse();
        }
    }
}
