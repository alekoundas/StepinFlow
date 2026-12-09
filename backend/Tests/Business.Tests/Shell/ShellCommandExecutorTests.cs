using Business.Shell;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using static Business.Tests.TestToken;

namespace Business.Tests.Shell
{
    /// <summary>
    /// Custom goes to the system's shell; every other mode to the port that does it, exiting 0 when
    /// it did what it says and 1 when not. The success codes, the result source and the pattern
    /// apply to both alike.
    /// </summary>
    public sealed class ShellCommandExecutorTests
    {
        private readonly FakeShellService _shell = new FakeShellService();
        private readonly FakeProcessService _processes = new FakeProcessService();
        private readonly FakeSystemActionService _systemActions = new FakeSystemActionService();

        private async Task<ShellCommandResultDto> ExecuteAsync(ShellCommandModeEnum mode, string value, int timeoutMilliseconds = 0,
            string successExitCodes = "0", ShellResultSourceEnum resultSource = ShellResultSourceEnum.STDOUT, string resultExtractPattern = "")
        {
            ShellCommandExecutor executor = new ShellCommandExecutor(_shell, _processes, _systemActions);

            return await executor.ExecuteAsync(new ShellCommandRequest
            {
                Mode = mode,
                Value = value,
                WorkingDirectory = @"C:\app",
                TimeoutMilliseconds = timeoutMilliseconds,
                SuccessExitCodes = successExitCodes,
                ResultSource = resultSource,
                ResultExtractPattern = resultExtractPattern,
            }, Ct);
        }


        // ================================================================
        // Custom
        // ================================================================

        [Fact]
        public async Task A_custom_command_is_executed_in_the_shell_where_the_step_starts_it()
        {
            _shell.Answer = new ShellOutput(0, "done", string.Empty);

            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CUSTOM, "npm run build");

            _shell.Executed.ShouldBe([@"npm run build | C:\app"]);
            result.ShouldSatisfyAllConditions(
                x => x.IsSuccess.ShouldBeTrue(),
                x => x.ResolvedCommand.ShouldBe("npm run build"),
                x => x.ResultValue.ShouldBe("done"));
        }

        [Fact]
        public async Task An_exit_code_the_step_does_not_accept_is_not_a_success()
        {
            _shell.Answer = new ShellOutput(3, string.Empty, "not found");

            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CUSTOM, "npm start", successExitCodes: "0, 1");

            result.ShouldSatisfyAllConditions(
                x => x.IsSuccess.ShouldBeFalse(),
                x => x.ErrorMessage.ShouldBeNull(),
                x => x.ExitCode.ShouldBe(3),
                x => x.StandardError.ShouldBe("not found"));
        }

        [Fact]
        public async Task The_result_is_the_part_of_the_output_the_step_asks_for()
        {
            _shell.Answer = new ShellOutput(0, "out", "took 1200 ms");

            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CUSTOM, "build", resultSource: ShellResultSourceEnum.STDERR, resultExtractPattern: @"(\d+) ms");

            result.ResultValue.ShouldBe("1200");
        }

        [Fact]
        public async Task A_custom_step_with_no_command_executes_nothing()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CUSTOM, "  ");

            result.ErrorMessage.ShouldBe("There is no command to execute.");
            _shell.Executed.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_command_that_outlasts_the_step_s_timeout_fails_saying_so()
        {
            _shell.NeverExits = true;

            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CUSTOM, "ping -t localhost", timeoutMilliseconds: 50);

            result.ShouldSatisfyAllConditions(
                x => x.IsSuccess.ShouldBeFalse(),
                x => x.ErrorMessage.ShouldBe("The command did not finish within 50 ms."));
        }

        [Fact]
        public async Task A_launch_is_not_executed_as_a_command()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.LAUNCH_APP, "notepad.exe");

            result.ErrorMessage.ShouldBe("A launch is started by its step, not executed as a command.");
            _shell.Executed.ShouldBeEmpty();
        }


        // ================================================================
        // The other modes
        // ================================================================

        [Fact]
        public async Task Every_mode_but_a_launch_is_done_by_something_and_none_by_the_shell()
        {
            _processes.Running.Add("chrome.exe");

            foreach (ShellCommandModeEnum mode in Enum.GetValues<ShellCommandModeEnum>().Where(x => x != ShellCommandModeEnum.LAUNCH_APP && x != ShellCommandModeEnum.CUSTOM))
            {
                string value = mode switch
                {
                    ShellCommandModeEnum.CHECK_INTERNET => "127.0.0.1",
                    ShellCommandModeEnum.SHUTDOWN_IN => "60",
                    _ => "chrome.exe",
                };

                ShellCommandResultDto result = await ExecuteAsync(mode, value);

                result.ErrorMessage.ShouldBeNull(mode.ToString());
            }

            _shell.Executed.ShouldBeEmpty();
        }

        [Fact]
        public async Task Kill_a_process_ends_every_process_of_the_name()
        {
            _processes.Running.Add("chrome.exe");

            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.KILL_PROCESS, " chrome.exe ");

            _processes.KilledByName.ShouldBe(["chrome.exe"]);
            result.IsSuccess.ShouldBeTrue();
        }

        // As taskkill did, so a Failure branch can tell it was not open.
        [Fact]
        public async Task Kill_a_process_fails_when_none_of_the_name_is_running()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.KILL_PROCESS, "chrome.exe");

            _processes.KilledByName.ShouldBeEmpty();
            result.ShouldSatisfyAllConditions(
                x => x.IsSuccess.ShouldBeFalse(),
                x => x.ExitCode.ShouldBe(1),
                x => x.StandardError.ShouldBe("No process named chrome.exe is running."),
                x => x.ResolvedCommand.ShouldBe("Ends every process named chrome.exe"));
        }

        [Fact]
        public async Task Kill_a_process_fails_saying_why_when_one_would_not_end()
        {
            _processes.Running.Add("game.exe");
            _processes.KillAllError = "1 of the 2 processes named game.exe would not end: Access is denied.";

            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.KILL_PROCESS, "game.exe");

            result.ShouldSatisfyAllConditions(
                x => x.ExitCode.ShouldBe(1),
                x => x.StandardError.ShouldBe("1 of the 2 processes named game.exe would not end: Access is denied."));
        }

        [Fact]
        public async Task Is_a_process_running_succeeds_only_while_one_is()
        {
            _processes.Running.Add("game.exe");

            (await ExecuteAsync(ShellCommandModeEnum.IS_PROCESS_RUNNING, "game.exe")).IsSuccess.ShouldBeTrue();
            (await ExecuteAsync(ShellCommandModeEnum.IS_PROCESS_RUNNING, "notepad.exe")).ExitCode.ShouldBe(1);
        }

        [Fact]
        public async Task A_mode_s_exit_code_is_judged_and_read_as_a_command_s_is()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.IS_PROCESS_RUNNING, "notepad.exe", successExitCodes: "0, 1", resultSource: ShellResultSourceEnum.EXIT_CODE);

            result.ShouldSatisfyAllConditions(
                x => x.IsSuccess.ShouldBeTrue(),
                x => x.ResultValue.ShouldBe("1"));
        }

        // As the validator says it, for a step tested from its form.
        [Fact]
        public async Task A_mode_given_no_parameter_says_what_it_needs()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CHECK_INTERNET, " ");

            result.ErrorMessage.ShouldBe("\"Check internet\" needs a host.");
        }

        [Fact]
        public async Task Check_internet_succeeds_when_the_host_answers()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CHECK_INTERNET, "127.0.0.1");

            result.IsSuccess.ShouldBeTrue();
        }

        // .invalid never resolves.
        [Fact]
        public async Task Check_internet_fails_for_a_host_that_cannot_be_found()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CHECK_INTERNET, "stepinflow.invalid");

            result.ShouldSatisfyAllConditions(
                x => x.IsSuccess.ShouldBeFalse(),
                x => x.ExitCode.ShouldBe(1),
                x => x.StandardError.ShouldStartWith("stepinflow.invalid could not be reached"));
        }

        [Fact]
        public async Task Shut_down_in_schedules_it_after_the_seconds_given()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.SHUTDOWN_IN, "90");

            result.IsSuccess.ShouldBeTrue();
            _systemActions.ShutdownsScheduled.ShouldBe([TimeSpan.FromSeconds(90)]);
        }

        [Fact]
        public async Task Shut_down_in_refuses_what_is_not_a_number_of_seconds()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.SHUTDOWN_IN, "soon");

            result.ErrorMessage.ShouldBe("\"soon\" is not a whole number of seconds.");
            _systemActions.ShutdownsScheduled.ShouldBeEmpty();
        }

        [Fact]
        public async Task Cancel_shutdown_fails_saying_why_when_there_is_none_to_call_off()
        {
            _systemActions.ShutdownError = "Unable to abort the system shutdown because no shutdown was in progress.";

            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CANCEL_SHUTDOWN, string.Empty);

            result.ShouldSatisfyAllConditions(
                x => x.IsSuccess.ShouldBeFalse(),
                x => x.ExitCode.ShouldBe(1),
                x => x.StandardError.ShouldBe("Unable to abort the system shutdown because no shutdown was in progress."));
        }

        [Fact]
        public async Task Cancel_shutdown_calls_off_the_one_scheduled()
        {
            ShellCommandResultDto result = await ExecuteAsync(ShellCommandModeEnum.CANCEL_SHUTDOWN, string.Empty);

            result.IsSuccess.ShouldBeTrue();
            _systemActions.ShutdownsCancelled.ShouldBe(1);
        }
    }
}
