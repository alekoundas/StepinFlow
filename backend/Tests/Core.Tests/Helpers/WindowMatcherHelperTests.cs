using Core.Enums;
using Core.Helpers;
using Core.Models.Business;

namespace Core.Tests.Helpers
{
    public sealed class WindowMatcherHelperTests
    {
        private static SystemWindow Window(string title, string processName, string windowClass = "")
        {
            return new SystemWindow { Title = title, ProcessName = processName, WindowClass = windowClass };
        }

        [Theory]
        [InlineData("Swag Labs - Chrome", "swag labs", TitleMatchModeEnum.CONTAINS, true)]
        [InlineData("Swag Labs - Chrome", "SWAG LABS - CHROME", TitleMatchModeEnum.EQUALS, true)]
        [InlineData("Swag Labs - Chrome", "Swag", TitleMatchModeEnum.STARTS_WITH, true)]
        [InlineData("Swag Labs - Chrome", "Chrome", TitleMatchModeEnum.STARTS_WITH, false)]
        [InlineData("Swag Labs - Chrome", @"^swag.*chrome$", TitleMatchModeEnum.REGEX, true)]
        [InlineData("Swag Labs - Chrome", "(unclosed", TitleMatchModeEnum.REGEX, false)]
        public void A_title_is_matched_by_its_mode_ignoring_case(string title, string pattern, TitleMatchModeEnum mode, bool matches)
        {
            WindowNameMatchHelper.IsTitleMatch(title, pattern, mode).ShouldBe(matches);
        }

        [Fact]
        public void The_process_name_must_agree_when_one_is_given()
        {
            WindowQuery query = new WindowQuery { ProcessName = "chrome", TitlePattern = "Swag", TitleMatchMode = TitleMatchModeEnum.CONTAINS };

            WindowNameMatchHelper.Matches(Window("Swag Labs", "CHROME"), query).ShouldBeTrue();
            WindowNameMatchHelper.Matches(Window("Swag Labs", "firefox"), query).ShouldBeFalse();
            WindowNameMatchHelper.Matches(Window("News", "chrome"), query).ShouldBeFalse();
        }

        // A flow made on Windows, executed on Linux, and the other way round.
        [Theory]
        [InlineData("Firestone", "Firestone.x86_64")]
        [InlineData("Firestone", "firestone.exe")]
        [InlineData("Firestone.x86_64", "Firestone")]
        [InlineData("Firestone.x86_64", "Firestone.exe")]
        public void A_process_matches_with_or_without_its_programs_ending(string processName, string wanted)
        {
            WindowNameMatchHelper.Matches(Window("Firestone", processName), new WindowQuery { ProcessName = wanted }).ShouldBeTrue();
        }

        // On Linux a process can be out of sight. A folder's window has the game's name in its title.
        [Theory]
        [InlineData("Firestone", "", "Firestone.x86_64", true)]
        [InlineData("Firestone", "dbus-broker", "Firestone.x86_64", true)]
        [InlineData("Firestone - Dolphin", "dolphin", "org.kde.dolphin", false)]
        public void A_window_is_matched_by_its_class_too_and_never_by_its_title_for_its_program(string title, string processName, string windowClass, bool matches)
        {
            WindowNameMatchHelper.Matches(Window(title, processName, windowClass), new WindowQuery { ProcessName = "Firestone" }).ShouldBe(matches);
        }

        [Fact]
        public void An_empty_query_matches_any_window()
        {
            WindowNameMatchHelper.Matches(Window("Anything", "any"), new WindowQuery()).ShouldBeTrue();
        }
    }
}
