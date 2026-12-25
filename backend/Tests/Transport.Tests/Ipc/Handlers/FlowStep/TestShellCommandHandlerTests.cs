using Core.Enums;
using Core.Models.Dtos;
using Core.Models.Business;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Test button of a command, which executes it. Each mode is the command service's to test.</summary>
    public sealed class TestShellCommandHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Theory]
        [InlineData("0,3", true)]
        [InlineData("0", false)]
        public async Task The_command_is_executed_as_the_form_has_it(string successExitCodes, bool isSuccess)
        {
            _app.Shell.Answer = new ShellOutput(3, "version 1.2.3\n", "a warning");
            FlowStepDto step = new FlowStepDto
            {
                FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND,
                ShellCommandValue = "tool --version",
                ShellWorkingDirectory = @"C:\tools",
                ShellSuccessExitCodes = successExitCodes,
                ShellResultSource = ShellResultSourceEnum.STDOUT,
                ResultExtractPattern = @"version (\S+)",
            };

            ShellCommandResultDto result = await _app.CallAsync<ShellCommandResultDto>("FlowStep.testShellCommand", step);

            _app.Shell.Executed.ShouldBe([@"tool --version | C:\tools"]);
            (result.IsSuccess, result.ErrorMessage, result.ExitCode).ShouldBe((isSuccess, null, 3));
            (result.ResolvedCommand, result.StandardOutput, result.StandardError, result.ResultValue).ShouldBe(("tool --version", "version 1.2.3\n", "a warning", "1.2.3"));
        }

        [Fact]
        public async Task A_form_with_no_command_yet_executes_nothing()
        {
            ShellCommandResultDto result = await _app.CallAsync<ShellCommandResultDto>("FlowStep.testShellCommand", new FlowStepDto { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND });

            (result.IsSuccess, result.ErrorMessage).ShouldBe((false, "There is no command to execute."));
            _app.Shell.Executed.ShouldBeEmpty();
        }
    }
}
