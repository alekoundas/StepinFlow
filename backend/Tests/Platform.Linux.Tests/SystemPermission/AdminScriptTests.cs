using Platform.Linux.SystemPermission;

namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>A script for root, with <see cref="FakePkexec"/> where pkexec stands.</summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class AdminScriptTests : IDisposable
    {
        private const string EXECUTES_IT = "exec \"$@\"";

        private readonly TestEnvironment _environment = new TestEnvironment();

        public AdminScriptTests()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Executes a stand-in for pkexec, as on Linux.");
        }

        public void Dispose()
        {
            _environment.Dispose();
        }

        [Fact]
        public async Task The_script_gets_its_argument_as_it_is()
        {
            using FakePkexec pkexec = new FakePkexec(_environment, EXECUTES_IT);
            string file = Path.Combine(pkexec.Folder, "written");
            string argument = "it's \"here\", $HOME\nand `there`";

            (await AdminScript.ExecuteAsync($"printf '%s' \"$1\" > '{file}'", argument)).ShouldBeEmpty();

            File.ReadAllText(file).ShouldBe(argument);
        }

        // A full pipe would stop it.
        [Fact]
        public async Task One_that_says_a_lot_comes_to_its_end()
        {
            using FakePkexec pkexec = new FakePkexec(_environment, EXECUTES_IT);
            string script = """
                i=0
                while [ $i -lt 3000 ]; do
                    echo "one more line, and it is this long, and it goes on until it is a hundred characters long: $i"
                    echo "one more line, and it is this long, and it goes on until it is a hundred characters long: $i" >&2
                    i=$((i + 1))
                done
                """;

            (await AdminScript.ExecuteAsync(script, string.Empty)).ShouldBeEmpty();
        }

        [Theory]
        [InlineData("exit 126", "The password dialog was closed, so nothing changed.")]
        [InlineData("exit 127", "The password was not accepted, or the desktop could not show its password dialog.")]
        [InlineData("echo 'The disk is full.' >&2; exit 1", "The rule could not be changed: The disk is full.")]
        public async Task Why_it_did_not_go_through_is_told(string pkexecDoes, string expected)
        {
            using FakePkexec pkexec = new FakePkexec(_environment, pkexecDoes);

            (await AdminScript.ExecuteAsync("exit 0", string.Empty)).ShouldBe(expected);
        }

        [Fact]
        public async Task A_system_without_pkexec_is_told()
        {
            _environment.Set("PATH", "/nowhere");

            (await AdminScript.ExecuteAsync("exit 0", string.Empty)).ShouldBe("This system has no pkexec, which asks for the admin password. Install it, then try again.");
        }
    }
}
