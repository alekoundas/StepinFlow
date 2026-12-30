using Platform.Linux.Processes;
using System.Globalization;

namespace Platform.Linux.Tests.Processes
{
    /// <summary>
    /// Over a folder laid out as /proc is, so it holds whatever processes a test needs, on any system.
    /// </summary>
    public sealed class ProcessTableTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-proc-").FullName;
        private readonly ProcessTable _processes;

        public ProcessTableTests()
        {
            _processes = new ProcessTable(_folder);
        }

        public void Dispose()
        {
            Directory.Delete(_folder, recursive: true);
        }

        [Theory]
        [InlineData("firefox")]
        [InlineData("Isolated (Web) Co")]
        public void A_process_is_named_by_its_program(string name)
        {
            Add(41, name, 'S', "/usr/lib64/firefox/firefox");

            _processes.NameOf(41).ShouldBe(name);
        }

        // Firestone's own, a Windows game under Wine, and a script, whose interpreter comes first.
        [Theory]
        [InlineData("Firestone.x86_6", "Firestone", "/home/someone/Steam/steamapps/common/Firestone/Firestone.x86_64", "-screen-fullscreen", "0")]
        [InlineData("A Longer Game.e", "A Longer Game", "Z:\\home\\someone\\games\\A Longer Game.exe")]
        [InlineData("gnome-extension", "gnome-extensions-app", "/usr/bin/gjs", "-m", "/usr/bin/gnome-extensions-app")]
        public void A_name_the_kernel_cut_is_read_whole_from_the_command_line(string cut, string name, params string[] commandLine)
        {
            Add(41, cut, 'S', commandLine);

            _processes.NameOf(41).ShouldBe(name);
        }

        // As one that writes a title over its command line, without the zero each argument ends with.
        [Fact]
        public void A_command_line_that_does_not_end_is_read_to_where_it_stops()
        {
            Add(41, "a-program-named", 'S');
            File.WriteAllText(Path.Combine(_folder, "41", "cmdline"), "/usr/bin/a-program-named-at-length");

            _processes.NameOf(41).ShouldBe("a-program-named-at-length");
        }

        // Steam starts a game through programs that carry its path after their own.
        [Theory]
        [InlineData("reaper", "reaper", "/home/someone/Steam/ubuntu12_32/reaper")]
        [InlineData("steam-launch-wr", "steam-launch-wrapper", "/home/someone/Steam/ubuntu12_32/steam-launch-wrapper")]
        [InlineData("pressure-vessel", "pressure-vessel", "/usr/bin/bwrap")]
        public void A_program_given_the_games_path_is_not_the_game(string cut, string name, string program)
        {
            Add(41, cut, 'S', program, "--", "/home/someone/Steam/steamapps/common/Firestone/Firestone.x86_64");

            _processes.NameOf(41).ShouldBe(name);
            _processes.IdsOf("Firestone").ShouldBeEmpty();
        }

        [Fact]
        public void The_processes_of_a_program_are_found_with_or_without_its_ending()
        {
            Add(41, "Firestone.x86_6", 'S', "/games/Firestone.x86_64");
            Add(42, "firestone.exe", 'R', "Z:\\games\\firestone.exe");
            Add(43, "firefox", 'S', "/usr/lib64/firefox/firefox");
            Directory.CreateDirectory(Path.Combine(_folder, "sys"));

            _processes.IdsOf("Firestone").Order().ShouldBe([41, 42]);
            _processes.IdsOf("FIRESTONE.EXE").Order().ShouldBe([41, 42]);
            _processes.IdsOf("Firestone.x86_64").Order().ShouldBe([41, 42]);
            _processes.IdsOf("Fire").ShouldBeEmpty();
        }

        // Exited, and listed until its parent takes note.
        [Fact]
        public void A_process_that_has_exited_is_not_running()
        {
            Add(41, "firefox", 'Z');

            _processes.NameOf(41).ShouldBeEmpty();
            _processes.NameOf(42).ShouldBeEmpty();
            _processes.IdsOf("firefox").ShouldBeEmpty();
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData(".exe")]
        [InlineData(".x86_64")]
        public void A_blank_name_is_no_program(string name)
        {
            Add(41, "", 'S');
            Add(42, "firefox", 'Z');

            _processes.IdsOf(name).ShouldBeEmpty();
        }

        // Read where the kernel has it, from the one process a test can be sure of.
        [Fact]
        public void The_tests_own_program_environment_and_control_groups_are_read()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux has /proc.");
            ProcessTable processes = new ProcessTable();

            processes.ProgramOf(Environment.ProcessId).ShouldBe(Environment.ProcessPath);
            processes.VariableOf(Environment.ProcessId, "PATH").ShouldBe(Environment.GetEnvironmentVariable("PATH"));
            processes.VariableOf(Environment.ProcessId, "NO_SUCH_VARIABLE").ShouldBeNull();
            processes.CgroupOf(Environment.ProcessId).ShouldNotBeEmpty();
        }

        [Fact]
        public void A_process_that_has_exited_says_nothing()
        {
            _processes.ProgramOf(42).ShouldBeNull();
            _processes.VariableOf(42, "PATH").ShouldBeNull();
            _processes.CgroupOf(42).ShouldBeEmpty();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Add(int processId, string name, char state, params string[] commandLine)
        {
            string id = processId.ToString(CultureInfo.InvariantCulture);
            string folder = Directory.CreateDirectory(Path.Combine(_folder, id)).FullName;

            File.WriteAllText(Path.Combine(folder, "stat"), $"{id} ({name}) {state} 1 {id} {id} 0 -1 4194304 2211 0 0 0\n");
            File.WriteAllText(Path.Combine(folder, "cmdline"), string.Concat(commandLine.Select(x => x + '\0')));
        }
    }
}
