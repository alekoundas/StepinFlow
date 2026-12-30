using Core.Ports;
using Platform.Windows.Processes;
using Tests.Shared.Ports;

namespace Platform.Windows.Tests.Processes
{
    /// <summary>Windows' programs: the test's own, none with a window, and asked only about any other.</summary>
    public sealed class ProcessServiceTests : BaseProcessServiceTests, IDisposable
    {
        private readonly TestPrograms _programs = new TestPrograms();
        private readonly ProcessService _processes = new ProcessService();

        public void Dispose()
        {
            _programs.Dispose();
        }

        protected override IProcessService Processes
        {
            get { return _processes; }
        }

        protected override string NoSuchProgram
        {
            get { return Name + ".exe"; }
        }

        protected override string Install(string name)
        {
            return _programs.Install(name);
        }

        protected override int Start(string program)
        {
            return _programs.Start(program);
        }


        // ================================================================
        // Finding
        // ================================================================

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
        [Theory]
        [InlineData("msedge")]
        [InlineData("msedge.exe")]
        public void A_name_registered_under_App_Paths_is_found(string program)
        {
            string edge = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe");
            Assert.SkipUnless(File.Exists(edge), "Edge is not installed.");

            _processes.FindProgram(program).ShouldBe(edge, StringCompareShould.IgnoreCase);
        }

        [Fact]
        public void A_folder_is_found_by_its_path()
        {
            _processes.FindProgram(Environment.SystemDirectory).ShouldBe(Environment.SystemDirectory);
        }

        // A flow made on Linux names its programs as Linux does.
        [Theory]
        [InlineData("google-chrome")]
        [InlineData("/usr/bin/firefox")]
        [InlineData(@"C:\no such folder\program.exe")]
        public void A_program_this_machine_lacks_is_not_found(string program)
        {
            _processes.FindProgram(program).ShouldBeNull();
        }


        // ================================================================
        // Starting
        // ================================================================

        // Windows' own script host has no window. The script makes a file where it stands, named as it is told.
        [Fact]
        public void The_folder_it_starts_in_and_its_arguments_reach_the_program()
        {
            string folder = Directory.CreateTempSubdirectory("sflw-launch-").FullName;
            string script = Path.Combine(folder, "script.js");
            File.WriteAllText(script, """
                var name = WScript.Arguments(0) + "," + WScript.Arguments(1);
                new ActiveXObject("Scripting.FileSystemObject").CreateTextFile(name).Close();
                """);

            _processes.Launch("wscript.exe", $"//B //Nologo \"{script}\" \"two words\" three", folder).ShouldBeNull();

            SpinWait.SpinUntil(() => File.Exists(Path.Combine(folder, "two words,three")), TimeSpan.FromSeconds(20)).ShouldBeTrue();
            SpinWait.SpinUntil(() => IsGone(folder), TimeSpan.FromSeconds(10)).ShouldBeTrue();
        }


        // ================================================================
        // Ending
        // ================================================================

        [Fact]
        public void A_process_ended_by_its_id_takes_everything_it_started_with_it()
        {
            string started = Install(Name);
            int parent = _programs.StartParentOf(started, Name + "-parent");
            _processes.IsRunning(Name).ShouldBeTrue();

            _processes.Kill(parent).ShouldBeTrue();

            SpinWait.SpinUntil(() => !_processes.IsRunning(Name) && !_processes.IsRunning(Name + "-parent"), TimeSpan.FromSeconds(10)).ShouldBeTrue();
        }

        [Fact]
        public void A_program_ended_by_its_name_leaves_what_it_started()
        {
            string started = Install(Name);
            _programs.StartParentOf(started, Name + "-parent");
            _processes.IsRunning(Name).ShouldBeTrue();

            _processes.KillAll(Name + "-parent").ShouldBeNull();

            SpinWait.SpinUntil(() => !_processes.IsRunning(Name + "-parent"), TimeSpan.FromSeconds(10)).ShouldBeTrue();
            _processes.IsRunning(Name).ShouldBeTrue();
        }

        // File Explorer's and the store apps' own programs, which hold the windows of others. These two are
        // the test's, ended by the id of its own.
        [Theory]
        [InlineData("explorer")]
        [InlineData("ApplicationFrameHost")]
        public void A_program_that_holds_the_windows_of_others_is_not_ended(string name)
        {
            int processId = Start(Install(name));

            _processes.Kill(processId).ShouldBeFalse();

            _processes.FindLauncher(processId).ShouldNotBeNull();
        }

        [Fact]
        public void StepinFlow_does_not_end_itself()
        {
            _processes.Kill(Environment.ProcessId).ShouldBeFalse();
        }

        // As one executed as administrator does.
        [Fact]
        public void A_program_that_refuses_to_end_says_why()
        {
            string program = Install(Name);
            int refusing = Start(program);
            Start(program);
            _programs.RefuseToEnd(refusing);

            _processes.Kill(refusing).ShouldBeFalse();
            string? notEnded = _processes.KillAll(Name);

            notEnded.ShouldNotBeNull();
            notEnded.ShouldStartWith($"1 of the 2 processes named {Name} would not end: ");
            _processes.FindLauncher(refusing).ShouldBe(program);
        }

        private static bool IsGone(string folder)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }
    }
}
