using System.Globalization;
using Core.Models.Business;
using Core.Ports;
using Platform.Linux.Shell;
using Tests.Shared.Ports;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.Shell
{
    /// <summary>bash itself, with commands that change nothing.</summary>
    public sealed class ShellServiceTests : BaseShellServiceTests, IDisposable
    {
        private readonly string _folder;
        private readonly ShellService _shell = new ShellService();

        public ShellServiceTests()
        {
            Assert.SkipUnless(File.Exists("/bin/bash"), "Only where bash is installed, as on Linux.");
            _folder = Directory.CreateTempSubdirectory("sflw-shell-").FullName;
        }

        public void Dispose()
        {
            Directory.Delete(_folder, recursive: true);
        }

        protected override IShellService Shell
        {
            get { return _shell; }
        }

        protected override string LongCommand
        {
            get { return "sleep 60"; }
        }

        [Fact]
        public async Task What_a_command_writes_and_its_errors_are_kept_apart()
        {
            ShellOutput output = await _shell.ExecuteAsync("echo one; echo wrong >&2; echo two", string.Empty, Ct);

            (output.ExitCode, output.StandardOutput, output.StandardError).ShouldBe((0, "one\ntwo", "wrong"));
        }

        [Theory]
        [InlineData("sh -c 'exit 3'", 3)]
        [InlineData("exit 5", 5)]
        [InlineData("sh -c 'exit 3'; echo went on", 0)]
        [InlineData("false | true", 0)]
        [InlineData("no-such-program", 127)]
        [InlineData("kill -9 $$", 137)]
        [InlineData("", 0)]
        public async Task The_exit_code_is_the_last_programs(string command, int exitCode)
        {
            ShellOutput output = await _shell.ExecuteAsync(command, string.Empty, Ct);

            output.ExitCode.ShouldBe(exitCode);
        }

        // An array, which Ubuntu's own sh refuses.
        [Fact]
        public async Task A_command_is_bashs_as_in_the_persons_own_terminal()
        {
            ShellOutput output = await _shell.ExecuteAsync("names=(Ann Βάσω); echo \"${names[1]}\"", string.Empty, Ct);

            (output.ExitCode, output.StandardOutput).ShouldBe((0, "Βάσω"));
        }

        [Fact]
        public async Task A_command_is_taken_as_it_is_written()
        {
            ShellOutput output = await _shell.ExecuteAsync("""who='Ann'; echo "$who said \"yes\" & 'no' \\ 100% | ^"; # and that is all""", string.Empty, Ct);

            (output.ExitCode, output.StandardOutput).ShouldBe((0, """Ann said "yes" & 'no' \ 100% | ^"""));
        }

        [Fact]
        public async Task A_command_executes_in_its_folder()
        {
            ShellOutput named = await _shell.ExecuteAsync("pwd", _folder, Ct);
            ShellOutput blank = await _shell.ExecuteAsync("pwd", " ", Ct);

            named.StandardOutput.ShouldBe(_folder);
            blank.StandardOutput.ShouldBe(Environment.CurrentDirectory);
        }

        // Only the line's own ending goes.
        [Fact]
        public async Task The_blanks_a_command_ends_with_are_kept()
        {
            ShellOutput output = await _shell.ExecuteAsync("printf ' one \\t\\n\\n'", string.Empty, Ct);

            output.StandardOutput.ShouldBe(" one \t");
        }

        // More than a pipe holds, on both of its outputs, so one that is not read stops the program.
        [Fact]
        public async Task A_command_that_writes_a_lot_is_read_to_its_end()
        {
            ShellOutput output = await _shell.ExecuteAsync("printf '%200000s' e >&2; printf '%200000s' o", string.Empty, Ct);

            (output.StandardOutput.Length, output.StandardError.Length).ShouldBe((200_000, 200_000));
        }

        [Fact]
        public async Task A_cancelled_command_takes_what_it_started_with_it()
        {
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);

            // What it starts leaves a file named by its process id.
            Task command = _shell.ExecuteAsync("sh -c 'touch $$; sleep 60' & wait", _folder, stop.Token);
            SpinWait.SpinUntil(() => Directory.GetFiles(_folder).Length > 0, TimeSpan.FromSeconds(30)).ShouldBeTrue();
            int processId = int.Parse(Path.GetFileName(Directory.GetFiles(_folder).Single()), CultureInfo.InvariantCulture);
            Directory.Exists($"/proc/{processId}").ShouldBeTrue();
            await stop.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(command);
            SpinWait.SpinUntil(() => !Directory.Exists($"/proc/{processId}"), TimeSpan.FromSeconds(10)).ShouldBeTrue();
        }
    }
}
