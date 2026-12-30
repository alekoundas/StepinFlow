using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class SystemCommandParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new SystemCommandParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void A_launch_starts_the_command_it_gives()
        {
            Read(@"Launch <[ Open it ]> <[ C:\Apps\app.exe --new ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP, Name = "Open it", ShellCommandValue = @"C:\Apps\app.exe --new" });
        }

        // The area says what starts it, and the launch only what goes after.
        [Theory]
        [InlineData("Launch <[ Open it ]> opens <[ Browser ]>", "")]
        [InlineData("Launch <[ Open it ]> opens <[ Browser ]> with <[ --new ]>", "--new")]
        [InlineData("Launch <[ Open it ]> opens <[ Browser ]> with <[  ]>", "")]
        public void A_launch_opens_the_area_it_names(string line, string arguments)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP, Name = "Open it", FlowArea = _above.Browser, ShellArguments = arguments });
        }

        [Theory]
        [InlineData("Shell <[ Clean ]> <[ echo 1 ]>", ShellCommandModeEnum.CUSTOM, "echo 1")]
        [InlineData("Shell <[ Clean ]> KILL_PROCESS <[ chrome.exe ]>", ShellCommandModeEnum.KILL_PROCESS, "chrome.exe")]
        [InlineData("Shell <[ Clean ]> IS_PROCESS_RUNNING <[ chrome.exe ]>", ShellCommandModeEnum.IS_PROCESS_RUNNING, "chrome.exe")]
        [InlineData("Shell <[ Clean ]> CHECK_INTERNET <[ 1.1.1.1 ]>", ShellCommandModeEnum.CHECK_INTERNET, "1.1.1.1")]
        [InlineData("Shell <[ Clean ]> <[  ]>", ShellCommandModeEnum.CUSTOM, "")]
        public void A_command_is_the_persons_own_unless_its_line_names_a_preset(string line, ShellCommandModeEnum mode, string value)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandMode = mode, Name = "Clean", ShellCommandValue = value });
        }

        [Theory]
        [InlineData("Wait <[ Clean ]>", 1, """Unexpected "Wait", expected "Launch" or "Shell".""")]
        [InlineData("Launch", 7, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Launch <[ Open ]>", 18, """Unexpected end of the line, expected "opens" or "<[".""")]
        [InlineData("Launch <[ Open ]> KILL_PROCESS <[ app.exe ]>", 19, """Unexpected "KILL_PROCESS", expected "opens" or "<[".""")]
        [InlineData("Launch <[ Open ]> <[ app.exe ]> with <[ --new ]>", 33, """Unexpected "with", expected the end of the line.""")]
        [InlineData("Launch <[ Open ]> opens Browser", 25, """Unexpected "Browser", expected "<[".""")]
        [InlineData("Launch <[ Open ]> opens <[ Browser ]> now", 39, """Unexpected "now", expected "with" or the end of the line.""")]
        [InlineData("Launch <[ Open ]> opens <[ Browser ]> with --new", 44, """Unexpected "--new", expected "<[".""")]
        [InlineData("Launch <[ Open ]> opens <[ Browser ]> with <[ --new ]> now", 56, """Unexpected "now", expected the end of the line.""")]
        [InlineData("Shell <[ Clean ]>", 18, """Unexpected end of the line, expected "KILL_PROCESS", "IS_PROCESS_RUNNING", "CHECK_INTERNET" or "<[".""")]
        [InlineData("Shell <[ Clean ]> opens <[ Browser ]>", 19, """Unexpected "opens", expected "KILL_PROCESS", "IS_PROCESS_RUNNING", "CHECK_INTERNET" or "<[".""")]
        [InlineData("Shell <[ Clean ]> 2 <[ chrome.exe ]>", 19, """Unexpected "2", expected "KILL_PROCESS", "IS_PROCESS_RUNNING", "CHECK_INTERNET" or "<[".""")]
        [InlineData("Shell <[ Clean ]> <[ echo 1 ]> now", 32, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
