using System.Runtime.Versioning;
using System.Text.Json;
using Core.Enums;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Tests.Shared;

namespace App.Tests
{
    /// <summary>
    /// The whole program, started and ended as Electron does it, in a home folder of the test's own. On Linux
    /// only: on Windows it would open the database of the StepinFlow installed there, and take its pipes.
    /// </summary>
    [UnsupportedOSPlatform("windows")]
    public sealed class ProgramTests : IDisposable
    {
        private const UnixFileMode OWNER_ALONE = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        private const UnixFileMode EVERYONE_READS = OWNER_ALONE | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(10);

        private readonly string _home;
        private readonly string _data;
        private readonly string _database;

        public ProgramTests()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Only on Linux, where the program can be given a home folder of its own.");

            _home = Directory.CreateTempSubdirectory("stepinflow-home-").FullName;
            _data = Path.Combine(_home, ".local/share/StepinFlow");

            // As an earlier start left it: a new database takes the program seconds.
            _database = Path.Combine(Directory.CreateDirectory(Path.Combine(_data, "Database")).FullName, "StepinFlowSQLite.db");
            TestDatabase.InFile(_database).Dispose();
        }

        public void Dispose()
        {
            Directory.Delete(_home, recursive: true);
        }

        // Without so much as ~/.local.
        private void MakeTheAccountNew()
        {
            Directory.Delete(Path.Combine(_home, ".local"), recursive: true);
        }

        private string[] Pipes()
        {
            return Directory.GetFiles(Path.Combine(_home, "run")).Select(Path.GetFileName).Order().ToArray()!;
        }

        // ================================================================
        // Its data folder
        // ================================================================

        [Fact]
        public async Task On_a_new_account_it_makes_a_folder_for_its_owner_alone()
        {
            MakeTheAccountNew();

            await using TestProgram program = new TestProgram(_home);
            await program.AskAsync("Flow.create", new { name = "Buy" });

            File.GetUnixFileMode(_data).ShouldBe(OWNER_ALONE);
        }

        [Fact]
        public async Task A_folder_others_can_read_is_closed_to_them()
        {
            File.SetUnixFileMode(_data, EVERYONE_READS);

            await using TestProgram program = new TestProgram(_home);
            await program.AskAsync("Flow.create", new { name = "Buy" });

            File.GetUnixFileMode(_data).ShouldBe(OWNER_ALONE);
        }

        // ================================================================
        // Its pipes
        // ================================================================

        [Fact]
        public async Task What_happens_is_told_over_the_second_pipe()
        {
            await using TestProgram program = new TestProgram(_home);
            await program.ListenAsync();

            JsonElement flowId = await program.AskAsync("Flow.create", new { name = "Buy" });

            await program.HearAsync(BroadcastTypeEnum.REPOSITORY_CHANGED, $$"""{"flowIds":[{{flowId}}]}""");
        }

        // ================================================================
        // The end
        // ================================================================

        [Fact]
        public async Task Closing_its_input_ends_it_and_the_next_start_has_all_that_was_saved()
        {
            await using (TestProgram program = new TestProgram(_home))
            {
                await program.AskAsync("Flow.create", new { name = "Buy" });
                Pipes().ShouldBe(["stepinflow-broadcast.sock", "stepinflow-request.sock"]);

                (await program.CloseAsync()).ShouldBe(0);

                Pipes().ShouldBeEmpty();
                (await program.ErrorsAsync()).ShouldBeEmpty();
            }

            await using TestProgram next = new TestProgram(_home);
            (await next.AskAsync("Flow.search", "Buy")).GetArrayLength().ShouldBe(1);
        }

        [Fact]
        public async Task Signing_out_ends_it_as_cleanly()
        {
            await using TestProgram program = new TestProgram(_home);
            await program.AskAsync("Flow.create", new { name = "Buy" });

            (await program.TerminateAsync()).ShouldBe(0);

            Pipes().ShouldBeEmpty();
        }

        [Fact]
        public async Task Closed_while_it_still_starts_it_finishes_that_and_ends()
        {
            MakeTheAccountNew();

            await using (TestProgram program = new TestProgram(_home))
                (await program.CloseAsync()).ShouldBe(0);

            await using TestProgram next = new TestProgram(_home);
            await next.AskAsync("Flow.create", new { name = "Buy" });
        }

        [Fact]
        public async Task Killed_it_starts_again_over_the_pipes_it_left()
        {
            await using (TestProgram program = new TestProgram(_home))
            {
                await program.AskAsync("Flow.create", new { name = "Buy" });
                await program.KillAsync();
            }
            Pipes().Length.ShouldBe(2);

            await using TestProgram next = new TestProgram(_home);
            (await next.AskAsync("Flow.search", "Buy")).GetArrayLength().ShouldBe(1);
        }

        // As Electron does to a start that is still going 10 seconds after StepinFlow is closed.
        [Fact]
        public async Task Killed_while_it_makes_its_database_the_next_start_finishes_it()
        {
            MakeTheAccountNew();
            await using AppDbContext db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_database};Pooling=False").Options);

            await using (TestProgram program = new TestProgram(_home))
            {
                SpinWait.SpinUntil(() => db.Database.GetAppliedMigrations().Any(), TimeSpan.FromSeconds(60)).ShouldBeTrue();
                await program.KillAsync();
            }
            db.Database.GetPendingMigrations().ShouldNotBeEmpty();

            await using TestProgram next = new TestProgram(_home);
            await next.AskAsync("Flow.create", new { name = "Buy" });
        }

        [Fact]
        public async Task A_command_being_tested_ends_with_it()
        {
            string started = Path.Combine(_home, "started");
            await using TestProgram program = new TestProgram(_home);
            Task answer = program.AskAsync("FlowStep.testShellCommand", new { shellCommandValue = $"echo $$ > {started}; sleep 600" });
            SpinWait.SpinUntil(() => File.Exists(started) && File.ReadAllText(started).EndsWith('\n'), TimeSpan.FromSeconds(60)).ShouldBeTrue();
            string command = $"/proc/{File.ReadAllText(started).Trim()}";
            Directory.Exists(command).ShouldBeTrue();

            (await program.CloseAsync()).ShouldBe(0);

            SpinWait.SpinUntil(() => !Directory.Exists(command), PATIENCE).ShouldBeTrue();
            await Should.ThrowAsync<IOException>(answer);
        }

        // ================================================================
        // What it says and asks
        // ================================================================

        // Electron keeps all of it in main.log, which starts over at 1 MB.
        [Fact]
        public async Task Its_log_leaves_out_every_database_command_and_web_request()
        {
            await using TestProgram program = new TestProgram(_home);
            await program.AskAsync("Settings.set", new { key = "AI_OLLAMA_URL", value = "http://127.0.0.1:1" });
            await program.AskAsync("Lookup.aiModels", new { });
            await program.CloseAsync();

            string log = await program.OutputAsync();
            log.ShouldContain("Ai document index is unavailable");
            log.ShouldContain("Could not list Ollama models at http://127.0.0.1:1");
            log.ShouldNotContain("Microsoft.EntityFrameworkCore.Database.Command");
            log.ShouldNotContain("System.Net.Http.HttpClient");
        }

        // On a desktop whose bus is nowhere, so what it asks for is refused at once.
        [Fact]
        public async Task Desktop_control_is_asked_for_at_launch()
        {
            await using TestProgram program = new TestProgram(_home, ("XDG_SESSION_TYPE", "wayland"), ("XDG_CURRENT_DESKTOP", "KDE"), ("DBUS_SESSION_BUS_ADDRESS", $"unix:path={_home}/nowhere"));
            await program.AskAsync("SystemPermission.getStatus", new { });
            await program.CloseAsync();

            (await program.ErrorsAsync()).ShouldContain("[DesktopPermission] Not granted: ");
        }
    }
}
