using Core.Helpers;

namespace Core.Tests.Helpers
{
    public sealed class ProcessNameHelperTests
    {
        [Theory]
        [InlineData("Firestone", "Firestone")]
        [InlineData("Firestone.exe", "Firestone")]
        [InlineData("FIRESTONE.EXE", "FIRESTONE")]
        [InlineData("Firestone.x86_64", "Firestone")]
        [InlineData(" chrome.exe ", "chrome")]
        [InlineData("Firestone.x86_64.exe", "Firestone")]
        [InlineData("org.kde.dolphin", "org.kde.dolphin")]
        public void An_ending_one_system_gives_its_programs_is_dropped(string name, string program)
        {
            ProcessNameHelper.WithoutEnding(name).ShouldBe(program);
        }
    }
}
