using System.Text;
using Core.Models.Business;
using Core.Ports;
using Microsoft.Win32;
using Platform.Windows.Processes;
using Platform.Windows.Shell;
using Tests.Shared.Ports;
using static Tests.Shared.TestToken;

namespace Platform.Windows.Tests.Shell
{
    /// <summary>PowerShell itself, with commands that change nothing.</summary>
    public sealed class ShellServiceTests : BaseShellServiceTests, IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-shell-").FullName;
        private readonly ShellService _shell = new ShellService();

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
            get { return "Start-Sleep 60"; }
        }

        [Fact]
        public async Task What_a_command_writes_and_its_errors_are_kept_apart()
        {
            ShellOutput output = await _shell.ExecuteAsync("Write-Output 'one'; [Console]::Error.WriteLine('wrong'); Write-Output 'two'", string.Empty, Ct);

            (output.ExitCode, output.StandardOutput, output.StandardError).ShouldBe((0, "one\r\ntwo", "wrong"));
        }

        // PowerShell's own answer is 0 or 1, whatever the program it executed last gave.
        [Theory]
        [InlineData("cmd /c exit 3", 3)]
        [InlineData("exit 5", 5)]
        [InlineData("cmd /c exit 3; Write-Output 'went on'", 0)]
        [InlineData("Get-Item 'no such file' -ErrorAction SilentlyContinue", 1)]
        [InlineData("throw 'wrong'", 1)]
        [InlineData("", 0)]
        public async Task The_exit_code_is_the_last_programs(string command, int exitCode)
        {
            ShellOutput output = await _shell.ExecuteAsync(command, string.Empty, Ct);

            output.ExitCode.ShouldBe(exitCode);
        }

        [Fact]
        public async Task A_command_is_taken_as_it_is_written()
        {
            ShellOutput output = await _shell.ExecuteAsync("""$who = "Ann"; "$who said ""yes"" & 'no' \ 100% | ^"; # and that is all""", string.Empty, Ct);

            (output.ExitCode, output.StandardOutput).ShouldBe((0, """Ann said "yes" & 'no' \ 100% | ^"""));
        }

        // Nobody is there to answer it.
        [Fact]
        public async Task A_command_that_asks_for_something_ends_there()
        {
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            limit.CancelAfter(TimeSpan.FromSeconds(30));

            ShellOutput output = await _shell.ExecuteAsync("$name = Read-Host 'Your name'; Write-Output $name", string.Empty, limit.Token);

            output.StandardOutput.ShouldBeEmpty();
            output.StandardError.ShouldNotBeEmpty();
        }

        // What it sets and prints would come with every command.
        [Fact]
        public async Task The_persons_own_profile_is_left_out()
        {
            ShellOutput output = await _shell.ExecuteAsync("[Environment]::GetCommandLineArgs() -contains '-NoProfile'", string.Empty, Ct);

            output.StandardOutput.ShouldBe("True");
        }

        [Fact]
        public async Task A_command_executes_in_its_folder()
        {
            ShellOutput named = await _shell.ExecuteAsync("(Get-Location).Path", _folder, Ct);
            ShellOutput blank = await _shell.ExecuteAsync("(Get-Location).Path", " ", Ct);

            named.StandardOutput.ShouldBe(_folder);
            blank.StandardOutput.ShouldBe(Environment.CurrentDirectory.TrimEnd('\\'));
        }

        // A console program writes in the code page Windows was set up with, and not in UTF-8.
        [Fact]
        public async Task What_a_console_program_writes_is_read_in_the_consoles_code_page()
        {
            string? codePage = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage", "OEMCP", null) as string;
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            string expected = Encoding.GetEncoding(int.Parse(codePage!, System.Globalization.CultureInfo.InvariantCulture)).GetString([0x82, 0x98, 0xE1]);

            ShellOutput output = await _shell.ExecuteAsync("[Console]::OpenStandardOutput().Write([byte[]](0x82, 0x98, 0xE1), 0, 3)", string.Empty, Ct);

            output.StandardOutput.ShouldBe(expected);
        }

        // More than a pipe holds, on both of its outputs, so one that is not read stops the program.
        [Fact]
        public async Task A_command_that_writes_a_lot_is_read_to_its_end()
        {
            ShellOutput output = await _shell.ExecuteAsync("[Console]::Error.Write('e' * 200000); [Console]::Out.Write('o' * 200000)", string.Empty, Ct);

            (output.StandardOutput.Length, output.StandardError.Length).ShouldBe((200_000, 200_000));
        }

        [Fact]
        public async Task A_cancelled_command_takes_what_it_started_with_it()
        {
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);

            // What it starts leaves a file named by its process id.
            Task command = _shell.ExecuteAsync($"powershell.exe -NoProfile -Command \"New-Item ('{_folder}\\' + `$PID); Start-Sleep 60\"", string.Empty, stop.Token);
            SpinWait.SpinUntil(() => Directory.GetFiles(_folder).Length > 0, TimeSpan.FromSeconds(30)).ShouldBeTrue();
            int processId = int.Parse(Path.GetFileName(Directory.GetFiles(_folder).Single()), System.Globalization.CultureInfo.InvariantCulture);
            ProcessService processes = new ProcessService();
            processes.FindLauncher(processId).ShouldNotBeNull();
            await stop.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(command);
            SpinWait.SpinUntil(() => processes.FindLauncher(processId) == null, TimeSpan.FromSeconds(10)).ShouldBeTrue();
        }
    }
}
