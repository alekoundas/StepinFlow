using Platform.Linux.Shell;
using Platform.Linux.SystemActions;

namespace Platform.Linux.Tests.SystemActions
{
    /// <summary>
    /// With programs of the test's own: the shell, copied under a name nothing else on the PC has,
    /// since a program is ended by its name.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class ProcessServiceTests : IDisposable
    {
        private const string LINUX_ONLY = "Only Linux finds, starts and ends programs this way.";

        private const string WAITS = "while :; do sleep 1; done";

        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-programs-").FullName;
        private readonly string _name = "sflw-" + Guid.NewGuid().ToString("N")[..12];
        private readonly ProcessTable _table = new ProcessTable();
        private readonly ProcessService _processes;

        public ProcessServiceTests()
        {
            _processes = new ProcessService(_table);
        }

        public void Dispose()
        {
            if (OperatingSystem.IsLinux())
            {
                foreach (string program in Directory.EnumerateFiles(_folder).Where(x => Path.GetFileName(x).StartsWith(_name, StringComparison.Ordinal)))
                    _processes.KillAll(Path.GetFileName(program));
            }

            Directory.Delete(_folder, recursive: true);
        }

        [Fact]
        public void A_name_is_found_on_the_path()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);

            string? found = _processes.FindProgram("sh");

            found.ShouldNotBeNull();
            found.ShouldEndWith("/sh");
        }

        [Fact]
        public void A_path_is_found_when_its_file_is_there()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);

            _processes.FindProgram("/bin/sh").ShouldBe("/bin/sh");
            _processes.FindProgram("/bin/no-such-program").ShouldBeNull();
        }

        // A flow made on Windows names its programs as Windows does.
        [Theory]
        [InlineData("C:\\Program Files\\Mozilla Firefox\\firefox.exe")]
        [InlineData("firefox.exe")]
        public void A_program_this_machine_lacks_is_not_found(string program)
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);

            _processes.FindProgram(program).ShouldBeNull();
            _processes.Launch(program, "", "").ShouldBe("there is no such program or file on this PC.");
        }

        [Fact]
        public void A_program_is_started_found_and_ended_by_its_name()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string program = Program(_name + ".x86_64");

            _processes.IsRunning(_name).ShouldBeFalse();
            _processes.Launch(program, $"-c \"{WAITS}\"", "").ShouldBeNull();

            _processes.IsRunning(_name).ShouldBeTrue();
            _processes.IsRunning(_name + ".exe").ShouldBeTrue();
            int processId = _table.IdsOf(_name).ShouldHaveSingleItem();
            _processes.GetExecutablePath(processId).ShouldBe(program);

            _processes.KillAll(_name).ShouldBeNull();

            SpinWait.SpinUntil(() => !Directory.Exists($"/proc/{processId}"), 5000).ShouldBeTrue();
            _processes.IsRunning(_name).ShouldBeFalse();
            _processes.GetExecutablePath(processId).ShouldBeNull();
        }

        // Or it would end as StepinFlow closes, or as it next writes a line.
        [Fact]
        public void What_is_started_shares_nothing_with_StepinFlow()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);

            _processes.Launch(Program(_name), $"-c \"{WAITS}\"", "").ShouldBeNull();

            int processId = _table.IdsOf(_name).ShouldHaveSingleItem();
            string[] stat = File.ReadAllText($"/proc/{processId}/stat").Split(' ');
            stat[5].ShouldBe(stat[0], "its session is its own");

            foreach (int stream in new[] { 0, 1, 2 })
                new FileInfo($"/proc/{processId}/fd/{stream}").LinkTarget.ShouldBe("/dev/null");
        }

        [Fact]
        public void The_folder_it_starts_in_and_its_arguments_reach_the_program()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            Program(_name);

            // A relative path is from that folder too.
            _processes.Launch($"./{_name}", "-c \"pwd > place; echo \\\"$0\\\" > first\" \"two words\"", _folder).ShouldBeNull();

            File.ReadAllText(Path.Combine(_folder, "place")).Trim().ShouldBe(_folder);
            File.ReadAllText(Path.Combine(_folder, "first")).Trim().ShouldBe("two words");
        }

        [Fact]
        public void A_windows_program_is_ended_with_everything_it_started()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string started = Program(_name + "-started");
            _processes.Launch(Program(_name), $"-c \"{started} -c '{WAITS}' & wait\"", "").ShouldBeNull();
            _processes.IsRunning(_name + "-started").ShouldBeTrue();

            _processes.Kill(_table.IdsOf(_name).ShouldHaveSingleItem()).ShouldBeTrue();

            SpinWait.SpinUntil(() => !_processes.IsRunning(_name) && !_processes.IsRunning(_name + "-started"), 5000).ShouldBeTrue();
        }

        // Force closing a window of plasmashell's would take the whole panel with it. This one is the
        // test's, told by its path from any the PC has, and ended by its id.
        [Fact]
        public async Task The_desktop_itself_is_not_ended()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string program = Program("plasmashell");
            _processes.Launch(program, $"-c \"{WAITS}\"", "").ShouldBeNull();
            int desktop = _table.IdsOf("plasmashell").Single(x => _processes.GetExecutablePath(x) == program);

            try
            {
                _processes.Kill(desktop).ShouldBeFalse();

                _table.NameOf(desktop).ShouldBe("plasmashell");
            }
            finally
            {
                await new ShellService().ExecuteAsync($"kill -9 {desktop}", string.Empty, CancellationToken.None);
            }
        }

        // A file just downloaded, an AppImage above all.
        [Fact]
        public void A_program_not_allowed_to_execute_says_so()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string program = Path.Combine(_folder, _name);
            File.WriteAllBytes(program, File.ReadAllBytes("/bin/sh"));

            string? notStarted = _processes.Launch(program, "", "");

            notStarted.ShouldNotBeNull();
            notStarted.ShouldStartWith("its file is not allowed to execute.");
        }

        [Fact]
        public void A_program_that_cannot_execute_says_so()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string program = Program(_name);
            File.WriteAllText(program, "#!/no/such/interpreter\n");

            string? notStarted = _processes.Launch(program, "", "");

            notStarted.ShouldNotBeNull();
            notStarted.ShouldStartWith("its file is there but this PC could not execute it.");
        }

        // Every file on a drive of Windows' may execute, and a shell would take any of them for a script.
        [Fact]
        public void A_document_is_opened_even_when_it_may_execute()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string document = Program("notes to self.txt");
            File.WriteAllText(document, $"touch '{_folder}/executed'\n");

            WithOpener(exitCode: 0).Launch(document, "", "").ShouldBeNull();

            Opened().ShouldBe(document);
            File.Exists(Path.Combine(_folder, "executed")).ShouldBeFalse();
        }

        [Fact]
        public void A_link_and_a_folder_go_to_what_the_desktop_opens_them_with()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            ProcessService processes = WithOpener(exitCode: 0);

            processes.Launch("steam://rungameid/1013320", "", "").ShouldBeNull();
            Opened().ShouldBe("steam://rungameid/1013320");

            processes.Launch(_folder, "", "").ShouldBeNull();
            Opened().ShouldBe(_folder);
        }

        [Fact]
        public void A_link_nothing_opens_says_so()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);

            WithOpener(exitCode: 4).Launch("steam://rungameid/1013320", "", "").ShouldBe("no program on this PC opens it.");
            new ProcessService(_table, "no-such-opener").Launch("steam://rungameid/1013320", "", "")
                .ShouldBe("no-such-opener, which opens links and documents, is not installed.");
        }

        // The program runs from the folder the AppImage's file is mounted at, which goes when it quits.
        [Fact]
        public void An_AppImages_program_is_started_by_its_file()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string appImage = Path.Combine(_folder, "App.AppImage");
            File.WriteAllText(appImage, "");

            int processId = StartedByAppImage(appImage, _folder);

            _processes.FindLauncher(processId).ShouldBe(appImage);
        }

        // What an AppImage's program starts inherits its two variables, from a folder not the AppImage's.
        [Fact]
        public void What_an_AppImage_starts_and_any_other_program_have_no_launcher()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string appImage = Path.Combine(_folder, "App.AppImage");
            File.WriteAllText(appImage, "");
            string program = Program(_name);

            int startedByIt = StartedByAppImage(appImage, Path.Combine(_folder, "elsewhere"));
            _processes.Launch(program, $"-c \"{WAITS}\"", "").ShouldBeNull();
            int any = _table.IdsOf(_name).ShouldHaveSingleItem();

            _processes.FindLauncher(startedByIt).ShouldBeNull();
            _processes.FindLauncher(any).ShouldBeNull();
            _processes.FindSteamGame(any).ShouldBeNull();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The copy keeps the shell's permission to execute, whatever is written into it after.
        private string Program(string name)
        {
            string path = Path.Combine(_folder, name);
            File.Copy("/bin/sh", path);
            return path;
        }

        // Writes down what it is asked to open.
        private ProcessService WithOpener(int exitCode)
        {
            string opener = Program("opener");
            File.WriteAllText(opener, $"#!/bin/sh\necho \"$1\" > '{_folder}/opened'\nexit {exitCode}\n");
            return new ProcessService(_table, opener);
        }

        private string Opened()
        {
            return File.ReadAllText(Path.Combine(_folder, "opened")).Trim();
        }

        // A shell that executes a second, which waits, with the two variables an AppImage gives its program.
        private int StartedByAppImage(string appImage, string appImageFolder)
        {
            string shell = Program(_name + "-shell");
            string program = Program(_name + "-app");
            _processes.Launch(shell, $"-c \"APPIMAGE='{appImage}' APPDIR='{appImageFolder}' exec '{program}' -c '{WAITS}'\"", "").ShouldBeNull();

            SpinWait.SpinUntil(() => _table.IdsOf(_name + "-app").Count == 1, 5000).ShouldBeTrue();
            return _table.IdsOf(_name + "-app")[0];
        }
    }
}
