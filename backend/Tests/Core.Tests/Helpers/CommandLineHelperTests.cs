using Core.Helpers;

namespace Core.Tests.Helpers
{
    public sealed class CommandLineHelperTests
    {
        [Theory]
        [InlineData("notepad.exe", "notepad.exe", "")]
        [InlineData("chrome.exe https://www.saucedemo.com", "chrome.exe", "https://www.saucedemo.com")]
        [InlineData("  chrome.exe   --incognito  https://a.b  ", "chrome.exe", "--incognito  https://a.b")]
        [InlineData("\"C:\\Program Files\\App\\app.exe\"", "C:\\Program Files\\App\\app.exe", "")]
        [InlineData("\"C:\\Program Files\\App\\app.exe\" --profile \"my profile\"", "C:\\Program Files\\App\\app.exe", "--profile \"my profile\"")]
        public void The_program_comes_first_and_the_rest_is_its_arguments(string commandLine, string program, string arguments)
        {
            CommandLineHelper.SplitProgram(commandLine, out string rest).ShouldBe(program);
            rest.ShouldBe(arguments);
        }

        // Half typed, rather than a quote that swallows the rest.
        [Fact]
        public void A_quote_that_never_closes_is_the_whole_program()
        {
            CommandLineHelper.SplitProgram("\"C:\\Program Files\\App", out string rest).ShouldBe("C:\\Program Files\\App");
            rest.ShouldBeEmpty();
        }

        [Theory]
        [InlineData("steam://rungameid/1013320", true)]
        [InlineData("https://www.saucedemo.com", true)]
        [InlineData("ms-settings:display", true)]
        [InlineData("C:\\Tools\\app.exe", false)]
        [InlineData("/home/someone/notes: today", false)]
        [InlineData("firefox", false)]
        public void A_link_names_what_opens_it_before_a_colon(string program, bool isLink)
        {
            CommandLineHelper.IsLink(program).ShouldBe(isLink);
        }
    }
}
