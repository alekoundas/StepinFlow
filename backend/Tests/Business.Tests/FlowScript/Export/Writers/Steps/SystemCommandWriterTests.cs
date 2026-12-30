using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class SystemCommandWriterTests
    {
        [Theory]
        [InlineData(ShellCommandModeEnum.CUSTOM, @"dir C:\", @"Shell           <[ Do it ]>   <[ dir C:\ ]>")]
        [InlineData(ShellCommandModeEnum.KILL_PROCESS, "chrome.exe", "Shell           <[ Do it ]>   KILL_PROCESS <[ chrome.exe ]>")]
        [InlineData(ShellCommandModeEnum.IS_PROCESS_RUNNING, "chrome.exe", "Shell           <[ Do it ]>   IS_PROCESS_RUNNING <[ chrome.exe ]>")]
        [InlineData(ShellCommandModeEnum.CHECK_INTERNET, "", "Shell           <[ Do it ]>   CHECK_INTERNET <[  ]>")]
        [InlineData(ShellCommandModeEnum.LAUNCH_APP, "notepad.exe", "Launch          <[ Do it ]>   <[ notepad.exe ]>")]
        public void A_command_names_itself_then_what_it_does(ShellCommandModeEnum mode, string command, string line)
        {
            new SystemCommandWriter(new FlowStep { Name = "Do it", ShellCommandMode = mode, ShellCommandValue = command }).Write().ShouldBe(line);
        }

        // The area says what starts it, so a command the step had before is not written.
        [Theory]
        [InlineData("", "Launch          <[ Open the shop ]>   opens <[ Browser ]>")]
        [InlineData("1", "Launch          <[ Open the shop ]>   opens <[ Browser ]>   with <[ 1 ]>")]
        [InlineData("https://www.saucedemo.com", "Launch          <[ Open the shop ]>   opens <[ Browser ]>   with <[ https://www.saucedemo.com ]>")]
        public void A_launch_of_an_area_names_the_area_and_its_own_arguments(string arguments, string line)
        {
            FlowStep step = new FlowStep
            {
                Name = "Open the shop",
                ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP,
                ShellCommandValue = "notepad.exe",
                ShellArguments = arguments,
                FlowArea = new FlowArea { Name = "Browser" },
            };

            new SystemCommandWriter(step).Write().ShouldBe(line);
        }

        // Empty rather than left out, so the line still reads and the validator can say so.
        [Fact]
        public void A_command_without_a_name_leaves_that_quote_empty()
        {
            new SystemCommandWriter(new FlowStep { ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP, ShellCommandValue = "app.exe" }).Write().ShouldBe("Launch          <[  ]>   <[ app.exe ]>");
        }
    }
}
