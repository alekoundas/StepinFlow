using Platform.Linux.Input;

namespace Platform.Linux.Tests.Input
{
    [Collection(NonParallelCollection.NAME)]
    public sealed class ScrollSettingsTests : IDisposable
    {
        private readonly TestEnvironment _environment = new TestEnvironment();
        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-settings-").FullName;

        public void Dispose()
        {
            _environment.Dispose();
            Directory.Delete(_folder, recursive: true);
        }

        [Theory]
        [InlineData("kdeglobals", "[KDE]\nWheelScrollLines=5\n")]
        [InlineData("kcminputrc", "[Mouse]\nWheelScrollLines=5\n")]
        public void The_persons_setting_is_found_in_either_of_Plasmas_files(string file, string settings)
        {
            _environment.Set("XDG_CONFIG_HOME", _folder);
            ScrollSettings.LinesPerNotch().ShouldBeNull();

            File.WriteAllText(Path.Combine(_folder, file), settings);

            ScrollSettings.LinesPerNotch().ShouldBe(5u);
        }

        // As most desktops leave it.
        [Fact]
        public void Without_a_folder_for_settings_they_are_in_the_home()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Windows has the home from somewhere else.");
            _environment.Set("XDG_CONFIG_HOME", null);
            _environment.Set("HOME", _folder);
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, ".config")).FullName, "kdeglobals"), "[KDE]\nWheelScrollLines=5\n");

            ScrollSettings.LinesPerNotch().ShouldBe(5u);
        }

        [Fact]
        public void The_lines_are_read_from_the_named_group()
        {
            string kdeglobals = "[General]\nWheelScrollLines=9\n\n[KDE]\nSingleClick=false\nWheelScrollLines=5\n";

            ScrollSettings.LinesPerNotch(kdeglobals, "KDE").ShouldBe(5u);
        }

        [Theory]
        [InlineData("[General]\nWheelScrollLines=9\n")]
        [InlineData("WheelScrollLines=9\n[KDE]\nSingleClick=false\n")]
        public void Another_group_or_none_setting_it_does_not_count(string settings)
        {
            ScrollSettings.LinesPerNotch(settings, "KDE").ShouldBeNull();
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
