using Platform.Linux.Input;

namespace Platform.Linux.Tests.Input
{
    public sealed class ScrollSettingsTests
    {
        [Fact]
        public void The_lines_are_read_from_the_named_group()
        {
            string kdeglobals = "[General]\nWheelScrollLines=9\n\n[KDE]\nSingleClick=false\nWheelScrollLines=5\n";

            ScrollSettings.LinesPerNotch(kdeglobals, "KDE").ShouldBe(5u);
        }

        [Fact]
        public void Another_group_setting_it_does_not_count()
        {
            ScrollSettings.LinesPerNotch("[General]\nWheelScrollLines=9\n", "KDE").ShouldBeNull();
        }

        [Fact]
        public void Windows_line_endings_read_the_same()
        {
            ScrollSettings.LinesPerNotch("[Mouse]\r\ncursorTheme=breeze_cursors\r\nWheelScrollLines=7\r\n", "Mouse").ShouldBe(7u);
        }

        [Theory]
        [InlineData("[KDE]\nWheelScrollLines=0\n")]
        [InlineData("[KDE]\nWheelScrollLines=-2\n")]
        [InlineData("[KDE]\nWheelScrollLines=three\n")]
        [InlineData("")]
        public void A_value_that_is_no_count_of_lines_is_not_set(string settings)
        {
            ScrollSettings.LinesPerNotch(settings, "KDE").ShouldBeNull();
        }
    }
}
