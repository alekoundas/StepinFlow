using Core.Ports;
using Platform.Linux.Processes;
using Platform.Linux.Shell;
using System.Runtime.Versioning;
using Tests.Shared.Ports;

namespace Platform.Linux.Tests.Processes
{
    /// <summary>
    /// With programs of the test's own: the shell, copied under a name nothing else on the PC has,
    /// since a program is ended by its name.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class ProcessServiceTests : BaseProcessServiceTests, IDisposable
    {
        private const string WAITS = "while :; do sleep 1; done";

        private readonly string _folder;
        private readonly ProcessTable _table = new ProcessTable();
        private readonly ProcessService _processes;

        public ProcessServiceTests()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux finds, starts and ends programs this way.");
            _folder = Directory.CreateTempSubdirectory("sflw-programs-").FullName;
            _processes = new ProcessService(_table);
        }

        public void Dispose()
        {
            foreach (string program in Directory.EnumerateFiles(_folder).Where(x => Path.GetFileName(x).StartsWith(Name, StringComparison.Ordinal)))
                _processes.KillAll(Path.GetFileName(program));

            Directory.Delete(_folder, recursive: true);
        }

        protected override IProcessService Processes
        {
            get { return _processes; }
        }

        protected override string NoSuchProgram
        {
            get { return Path.Combine(_folder, "no-such-program"); }
        }

        // The copy keeps the shell's permission to execute, whatever is written into it after.
        protected override string Install(string name)
        {
            string path = Path.Combine(_folder, name);
            File.Copy("/bin/sh", path);
            return path;
        }

        protected override int Start(string program)
        {
            string name = Path.GetFileName(program);
            List<int> before = _table.IdsOf(name);
            _processes.Launch(program, $"-c \"{WAITS}\"", string.Empty).ShouldBeNull();

            return _table.IdsOf(name).Except(before).ShouldHaveSingleItem();
        }


        // ================================================================
        // Finding
        // ================================================================

        [Fact]
        public void A_name_is_found_on_the_path()
        {
            string? found = _processes.FindProgram("sh");

            found.ShouldNotBeNull();
            found.ShouldEndWith("/sh");
        }

        [Fact]
        public void A_path_is_found_when_its_file_is_there()
        {
            _processes.FindProgram("/bin/sh").ShouldBe("/bin/sh");
            _processes.FindProgram("/bin/no-such-program").ShouldBeNull();
        }

        // A flow made on Windows names its programs as Windows does.
        [Theory]
        [InlineData("C:\\Program Files\\Mozilla Firefox\\firefox.exe")]
        [InlineData("firefox.exe")]
        public void A_program_this_machine_lacks_is_not_found(string program)
        {
            _processes.FindProgram(program).ShouldBeNull();
            _processes.Launch(program, "", "").ShouldBe("there is no such program or file on this PC.");
        }

        // As Unity names a game's.
        [Fact]
        public void A_program_whose_file_has_an_ending_goes_by_its_name_without_it()
        {
            string program = Install(Name + ".x86_64");
            int processId = Start(program);

            _processes.IsRunning(Name).ShouldBeTrue();
            _processes.FindLauncher(processId).ShouldBe(program);

            _processes.KillAll(Name).ShouldBeNull();
            SpinWait.SpinUntil(() => !_processes.IsRunning(Name), 5000).ShouldBeTrue();
        }


        // ================================================================
        // Starting
        // ================================================================

        // Or it would end as StepinFlow closes, or as it next writes a line.
        [Fact]
        public void What_is_started_shares_nothing_with_StepinFlow()
        {
            int processId = Start(Install(Name));

            string[] stat = File.ReadAllText($"/proc/{processId}/stat").Split(' ');
            stat[5].ShouldBe(stat[0], "its session is its own");

            foreach (int stream in new[] { 0, 1, 2 })
                new FileInfo($"/proc/{processId}/fd/{stream}").LinkTarget.ShouldBe("/dev/null");
        }

        [Fact]
        public void The_folder_it_starts_in_and_its_arguments_reach_the_program()
        {
            Install(Name);

            // A relative path is from that folder too.
            _processes.Launch($"./{Name}", "-c \"pwd > place; echo \\\"$0\\\" > first\" \"two words\"", _folder).ShouldBeNull();

            File.ReadAllText(Path.Combine(_folder, "place")).Trim().ShouldBe(_folder);
            File.ReadAllText(Path.Combine(_folder, "first")).Trim().ShouldBe("two words");
        }

        // A file just downloaded, an AppImage above all.
        [Fact]
        public void A_program_not_allowed_to_execute_says_so()
        {
            string program = Path.Combine(_folder, Name);
            File.WriteAllBytes(program, File.ReadAllBytes("/bin/sh"));

            string? notStarted = _processes.Launch(program, "", "");

            notStarted.ShouldNotBeNull();
            notStarted.ShouldStartWith("its file is not allowed to execute.");
        }

        // As the system keeps some of its own.
        [Fact]
        [UnsupportedOSPlatform("windows")]
        public void A_program_that_may_be_executed_but_not_read_is_started()
        {
            string program = Install(Name);
            File.SetUnixFileMode(program, UnixFileMode.UserExecute);

            _processes.Launch(program, $"-c \"{WAITS}\"", string.Empty).ShouldBeNull();

            _processes.IsRunning(Name).ShouldBeTrue();
        }

        [Fact]
        public void A_folder_to_start_in_that_is_not_there_is_told()
        {
            string program = Install(Name);

            _processes.Launch(program, string.Empty, Path.Combine(_folder, "no-such-folder")).ShouldNotBeNullOrWhiteSpace();
        }

        [Fact]
        public void A_program_that_cannot_execute_says_so()
        {
            string program = Install(Name);
            File.WriteAllText(program, "#!/no/such/interpreter\n");

            string? notStarted = _processes.Launch(program, "", "");

            notStarted.ShouldNotBeNull();
            notStarted.ShouldStartWith("its file is there but this PC could not execute it.");
        }

        // Every file on a drive of Windows' may execute, and a shell would take any of them for a script.
        [Fact]
        public void A_document_is_opened_even_when_it_may_execute()
        {
            string document = Install("notes to self.txt");
            File.WriteAllText(document, $"touch '{_folder}/executed'\n");

            WithOpener(exitCode: 0).Launch(document, "", "").ShouldBeNull();

            Opened().ShouldBe(document);
            File.Exists(Path.Combine(_folder, "executed")).ShouldBeFalse();
        }

        [Fact]
        public void A_link_and_a_folder_go_to_what_the_desktop_opens_them_with()
        {
            ProcessService processes = WithOpener(exitCode: 0);

            processes.Launch("steam://rungameid/1013320", "", "").ShouldBeNull();
            Opened().ShouldBe("steam://rungameid/1013320");

            processes.Launch(_folder, "", "").ShouldBeNull();
            Opened().ShouldBe(_folder);
        }

        [Fact]
        public void A_link_nothing_opens_says_so()
        {
            WithOpener(exitCode: 4).Launch("steam://rungameid/1013320", "", "").ShouldBe("no program on this PC opens it.");
            new ProcessService(_table, "no-such-opener").Launch("steam://rungameid/1013320", "", "")
                .ShouldBe("no-such-opener, which opens links and documents, is not installed.");
        }


        // ================================================================
        // Ending
        // ================================================================

        [Fact]
        public void A_process_ended_by_its_id_takes_everything_it_started_with_it()
        {
            string started = Install(Name + "-started");
            _processes.Launch(Install(Name), $"-c \"{started} -c '{WAITS}' & wait\"", "").ShouldBeNull();
            _processes.IsRunning(Name + "-started").ShouldBeTrue();

            _processes.Kill(_table.IdsOf(Name).ShouldHaveSingleItem()).ShouldBeTrue();

            SpinWait.SpinUntil(() => !_processes.IsRunning(Name) && !_processes.IsRunning(Name + "-started"), 5000).ShouldBeTrue();
        }

        [Fact]
        public void A_program_ended_by_its_name_leaves_what_it_started()
        {
            string started = Install(Name + "-started");
            _processes.Launch(Install(Name), $"-c \"{started} -c '{WAITS}' & wait\"", "").ShouldBeNull();
            _processes.IsRunning(Name + "-started").ShouldBeTrue();

            _processes.KillAll(Name).ShouldBeNull();

            SpinWait.SpinUntil(() => !_processes.IsRunning(Name), 5000).ShouldBeTrue();
            _processes.IsRunning(Name + "-started").ShouldBeTrue();
        }

        // Force closing a window of plasmashell's would take the whole panel with it. This one is the
        // test's, told by its path from any the PC has, and ended by its id.
        [Theory]
        [InlineData("plasmashell")]
        [InlineData("kwin_wayland")]
        [InlineData("gnome-shell")]
        public async Task The_desktop_itself_is_not_ended(string name)
        {
            int desktop = Start(Install(name));

            try
            {
                _processes.Kill(desktop).ShouldBeFalse();

                _table.NameOf(desktop).ShouldBe(name);
            }
            finally
            {
                await new ShellService().ExecuteAsync($"kill -9 {desktop}", string.Empty, CancellationToken.None);
            }
        }

        [Fact]
        public void StepinFlow_does_not_end_itself()
        {
            _processes.Kill(Environment.ProcessId).ShouldBeFalse();
        }

        // The first is the system's own first process, which the kernel lets nobody end. The second ended meanwhile.
        [Fact]
        public void A_program_of_another_user_says_why_it_goes_on()
        {
            Assert.SkipWhen(Environment.IsPrivilegedProcess, "Only root may end the programs of others.");
            string processes = Directory.CreateDirectory(Path.Combine(_folder, "processes")).FullName;
            foreach (int processId in new[] { 1, int.MaxValue })
                File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(processes, $"{processId}")).FullName, "stat"), $"{processId} (sflw) S 1");

            string? notEnded = new ProcessService(new ProcessTable(processes)).KillAll("sflw");

            notEnded.ShouldNotBeNull();
            notEnded.ShouldStartWith("1 of the 2 processes named sflw would not end: ");
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Writes down what it is asked to open.
        private ProcessService WithOpener(int exitCode)
        {
            string opener = Install("opener");
            File.WriteAllText(opener, $"#!/bin/sh\necho \"$1\" > '{_folder}/opened'\nexit {exitCode}\n");
            return new ProcessService(_table, opener);
        }

        private string Opened()
        {
            return File.ReadAllText(Path.Combine(_folder, "opened")).Trim();
        }
    }
}
