using Core.Ports;
using Shouldly;
using Xunit;

namespace Tests.Shared.Ports
{
    /// <summary>
    /// What Business counts on from the programs of any system. Each system's service passes these with
    /// programs of the test's own, and so does the fake that stands in for it.
    /// A blank name is only asked about: ending what it named by mistake would end the whole PC.
    /// </summary>
    public abstract class BaseProcessServiceTests
    {
        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(10);

        /// <summary>One nothing else on the PC has, since a program is ended by its name.</summary>
        protected string Name { get; } = "sflw-" + Guid.NewGuid().ToString("N")[..12];

        protected abstract IProcessService Processes { get; }

        /// <summary>Puts a program of this name on the PC, and gives its path.</summary>
        protected abstract string Install(string name);

        /// <summary>Starts it, to go on until it is ended, and gives its process id.</summary>
        protected abstract int Start(string program);

        /// <summary>A program this PC lacks.</summary>
        protected abstract string NoSuchProgram { get; }


        // ================================================================
        // Finding
        // ================================================================

        [Fact]
        public void A_program_is_running_under_its_name_with_or_without_its_ending()
        {
            string program = Install(Name);
            Processes.IsRunning(Name).ShouldBeFalse();

            Start(program);

            Processes.IsRunning(Name).ShouldBeTrue();
            Processes.IsRunning(Name + ".exe").ShouldBeTrue();
            Processes.IsRunning(Name + ".x86_64").ShouldBeTrue();
            Processes.IsRunning(Name.ToUpperInvariant()).ShouldBeTrue();
            Processes.IsRunning(Name[..^1]).ShouldBeFalse();
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData(".exe")]
        public void A_blank_name_is_no_program(string name)
        {
            Start(Install(Name));

            Processes.IsRunning(name).ShouldBeFalse();
        }

        [Fact]
        public void A_program_is_found_by_its_path()
        {
            string program = Install(Name);

            Processes.FindProgram(program).ShouldBe(program);
        }

        [Fact]
        public void A_running_program_is_started_again_by_its_launcher()
        {
            string program = Install(Name);
            int processId = Start(program);

            Processes.FindLauncher(processId).ShouldBe(program);

            Processes.Kill(processId).ShouldBeTrue();
            SpinWait.SpinUntil(() => Processes.FindLauncher(processId) == null, PATIENCE).ShouldBeTrue();
        }

        [Fact]
        public void A_program_this_PC_lacks_is_neither_found_nor_started()
        {
            Processes.FindProgram(NoSuchProgram).ShouldBeNull();

            Processes.Launch(NoSuchProgram, string.Empty, string.Empty).ShouldNotBeNullOrWhiteSpace();
        }


        // ================================================================
        // Ending
        // ================================================================

        [Fact]
        public void A_program_is_ended_by_its_name_however_often_it_runs()
        {
            string program = Install(Name);
            Start(program);
            Start(program);

            Processes.KillAll(Name + ".exe").ShouldBeNull();

            SpinWait.SpinUntil(() => !Processes.IsRunning(Name), PATIENCE).ShouldBeTrue();
        }

        [Fact]
        public void One_of_a_programs_processes_is_ended_by_its_id()
        {
            string program = Install(Name);
            int first = Start(program);
            int second = Start(program);

            Processes.Kill(first).ShouldBeTrue();
            SpinWait.SpinUntil(() => Processes.FindLauncher(first) == null, PATIENCE).ShouldBeTrue();
            Processes.IsRunning(Name).ShouldBeTrue();

            Processes.Kill(second).ShouldBeTrue();
            SpinWait.SpinUntil(() => !Processes.IsRunning(Name), PATIENCE).ShouldBeTrue();
        }

        [Fact]
        public void What_is_not_running_has_ended()
        {
            Processes.KillAll(Name).ShouldBeNull();
            Processes.Kill(int.MaxValue).ShouldBeTrue();
        }
    }
}
