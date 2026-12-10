using Platform.Linux.SystemActions;

namespace Platform.Linux.Tests.SystemActions
{
    public sealed class ProcessServiceTests
    {
        private const string LINUX_ONLY = "Only Linux looks a program up this way.";

        private readonly ProcessService _processes = new ProcessService();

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
        }
    }
}
