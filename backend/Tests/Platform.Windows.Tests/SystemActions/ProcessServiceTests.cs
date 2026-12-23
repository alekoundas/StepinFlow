using Platform.Windows.SystemActions;

namespace Platform.Windows.Tests.SystemActions
{
    public sealed class ProcessServiceTests
    {
        private readonly ProcessService _processes = new ProcessService();

        [Fact]
        public void A_path_is_found_when_its_file_is_there()
        {
            string program = Environment.ProcessPath!;

            _processes.FindProgram(program).ShouldBe(program);
            _processes.FindProgram(Path.Combine(Path.GetDirectoryName(program)!, "no-such-program.exe")).ShouldBeNull();
        }

        [Theory]
        [InlineData("cmd")]
        [InlineData("cmd.exe")]
        [InlineData("CMD.EXE")]
        public void A_name_is_found_on_the_path_with_or_without_its_ending(string program)
        {
            string? found = _processes.FindProgram(program);

            found.ShouldNotBeNull();
            Path.GetFileName(found).ShouldBe("cmd.exe", StringCompareShould.IgnoreCase);
        }

        // Edge's folder is on no PATH: its installer registers it under App Paths instead.
        [Fact]
        public void A_name_registered_under_App_Paths_is_found()
        {
            string edge = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe");
            Assert.SkipUnless(File.Exists(edge), "Edge is not installed.");

            _processes.FindProgram("msedge").ShouldNotBeNull();
        }

        [Fact]
        public void A_program_is_running_under_its_name_with_or_without_its_ending()
        {
            string program = Path.GetFileName(Environment.ProcessPath!);

            _processes.IsRunning(program).ShouldBeTrue();
            _processes.IsRunning(Path.GetFileNameWithoutExtension(program)).ShouldBeTrue();
            _processes.IsRunning("no-such-program.exe").ShouldBeFalse();
        }

        [Fact]
        public void A_process_is_started_again_by_its_program()
        {
            _processes.FindLauncher(Environment.ProcessId).ShouldBe(Environment.ProcessPath);
            _processes.FindLauncher(int.MaxValue).ShouldBeNull();
        }

        // .NET takes a blank name for every process there is, which a kill would then end.
        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData(".exe")]
        public void A_blank_name_is_no_program(string name)
        {
            _processes.IsRunning(name).ShouldBeFalse();
        }

        // A flow made on Linux names its programs as Linux does.
        [Theory]
        [InlineData("google-chrome")]
        [InlineData("/usr/bin/firefox")]
        public void A_program_this_machine_lacks_is_not_found(string program)
        {
            _processes.FindProgram(program).ShouldBeNull();
        }
    }
}
