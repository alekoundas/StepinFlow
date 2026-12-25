using System.Runtime.Versioning;
using Core.Paths;

namespace Core.Tests.Paths
{
    /// <summary>
    /// Where StepinFlow keeps what is the person's: every version has to look in the same places, and
    /// Electron for the same pipes. An execution's folder and screenshot names come from the database,
    /// so a name becomes a path only when it lands directly inside the folder before it.
    /// </summary>
    public sealed class PathServiceTests : IDisposable
    {
        private const string RUNTIME = "/run/user/1000";

        private readonly string _home = Directory.CreateTempSubdirectory("stepinflow-paths-").FullName;
        private readonly string _data;
        private readonly string _history;
        private readonly PathService _paths;

        public PathServiceTests()
        {
            _data = Path.Combine(_home, "StepinFlow");
            _history = Path.Combine(_data, "Execution History");
            _paths = new PathService(_data, RUNTIME);
        }

        public void Dispose()
        {
            Directory.Delete(_home, recursive: true);
        }


        // ================================================================
        // The folders
        // ================================================================

        // This one is the person's real folder, so it is asked for what makes nothing.
        [Fact]
        public void The_apps_data_is_in_the_persons_own_folder()
        {
            string? folder = Environment.GetEnvironmentVariable("LOCALAPPDATA");
            if (!OperatingSystem.IsWindows())
                folder = Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? Path.Combine(Environment.GetEnvironmentVariable("HOME").ShouldNotBeNull(), ".local", "share");

            new PathService().GetExecutionFolderPath("Login").ShouldBe(Path.Combine(folder.ShouldNotBeNull(), "StepinFlow", "Execution History", "Login"));
        }

        [Fact]
        public void Everything_in_it_is_where_the_last_version_left_it()
        {
            _paths.GetAppDataPath().ShouldBe(_data);
            _paths.GetDatabaseFilePath().ShouldBe(Path.Combine(_data, "Database", "StepinFlowSQLite.db"));
            _paths.GetRepositoryPath().ShouldBe(Path.Combine(_data, "Repository"));
            _paths.GetExecutionHistoryDataPath().ShouldBe(_history);
            _paths.GetExportDataPath().ShouldBe(Path.Combine(_data, "Export"));
            _paths.GetTempDataPath().ShouldBe(Path.Combine(_data, "Temp"));
            _paths.GetOcrReadersPath().ShouldBe(Path.Combine(_data, "OcrReaders"));
            _paths.GetAiDocumentsIndexDataPath().ShouldBe(Path.Combine(_data, "AiDocumentsIndex"));
        }

        [Fact]
        public void A_folder_is_made_as_its_path_is_asked_for()
        {
            Directory.Exists(_paths.GetAppDataPath()).ShouldBeTrue();
            Directory.Exists(Path.GetDirectoryName(_paths.GetDatabaseFilePath())).ShouldBeTrue();
            Directory.Exists(_paths.GetRepositoryPath()).ShouldBeTrue();
            Directory.Exists(_paths.GetExecutionHistoryDataPath()).ShouldBeTrue();
            Directory.Exists(_paths.GetExportDataPath()).ShouldBeTrue();
            Directory.Exists(_paths.GetTempDataPath()).ShouldBeTrue();
            Directory.Exists(_paths.GetOcrReadersPath()).ShouldBeTrue();
            Directory.Exists(_paths.GetAiDocumentsIndexDataPath()).ShouldBeTrue();
        }

        [Fact]
        public void The_database_file_itself_is_not_made()
        {
            File.Exists(_paths.GetDatabaseFilePath()).ShouldBeFalse();
        }

        [Fact]
        public void The_models_are_beside_the_app_unless_a_test_has_its_own()
        {
            string own = Path.Combine(_home, "models");

            _paths.GetAiModelsPath().ShouldBe(Path.Combine(AppContext.BaseDirectory, "AiModels"));
            new PathService(_data, RUNTIME, own).GetAiModelsPath().ShouldBe(own);
            Directory.Exists(own).ShouldBeFalse();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        [UnsupportedOSPlatform("windows")]
        public void On_Linux_nobody_else_can_look_into_it(bool isThere)
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "The profile folder on Windows is the person's own.");

            if (isThere)
                Directory.CreateDirectory(_data, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

            _paths.MakeAppDataPathPrivate();

            File.GetUnixFileMode(_data).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        [Fact]
        public void On_Windows_it_is_left_alone()
        {
            Assert.SkipUnless(OperatingSystem.IsWindows(), "Linux has it made private.");

            _paths.MakeAppDataPathPrivate();

            Directory.Exists(_data).ShouldBeFalse();
        }


        // ================================================================
        // The pipes
        // ================================================================

        // Electron builds the same two names (pipePath, backend-service.ts).
        [Fact]
        public void The_apps_pipes_are_where_Electron_looks()
        {
            (string, string) expected = ($"{RUNTIME}/stepinflow-request.sock", $"{RUNTIME}/stepinflow-broadcast.sock");
            if (OperatingSystem.IsWindows())
                expected = ("stepinflow-request", "stepinflow-broadcast");

            (_paths.GetPipePathRequest(), _paths.GetPipePathBroadcast()).ShouldBe(expected);
        }

        // Or a test would answer the StepinFlow that is open on the same PC.
        [Fact]
        public void With_another_data_folder_the_pipes_are_others()
        {
            PathService other = new PathService(_data + "-test", RUNTIME);

            other.GetPipePathRequest().ShouldNotBe(_paths.GetPipePathRequest());
            other.GetPipePathBroadcast().ShouldNotBe(_paths.GetPipePathBroadcast());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void On_Linux_without_a_runtime_folder_it_says_why_there_is_no_pipe(string? runtimePath)
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "A pipe on Windows is in no folder.");

            PathService paths = new PathService(_data, runtimePath);

            Should.Throw<InvalidOperationException>(() => paths.GetPipePathRequest()).Message.ShouldStartWith("XDG_RUNTIME_DIR is not set");
            Should.Throw<InvalidOperationException>(() => paths.GetPipePathBroadcast()).Message.ShouldStartWith("XDG_RUNTIME_DIR is not set");
        }


        // ================================================================
        // An execution's screenshots
        // ================================================================

        // A name no folder can have is cleaned, as FileNameHelperTests shows.
        [Theory]
        [InlineData("Firestone", "Firestone - 2026-11-28 05.12.33")]
        [InlineData("Buy/Sell", "Buy Sell - 2026-11-28 05.12.33")]
        [InlineData("", "Flow - 2026-11-28 05.12.33")]
        public void An_executions_folder_is_named_after_its_flow_and_its_start(string flowName, string folderName)
        {
            _paths.GetExecutionFolderName(flowName, new DateTime(2026, 11, 28, 5, 12, 33, DateTimeKind.Utc)).ShouldBe(folderName);
        }

        [Fact]
        public void An_executions_folder_is_directly_inside_the_history()
        {
            _paths.GetExecutionFolderPath("Firestone - 2026-11-28 05.12.33").ShouldBe(Path.Combine(_history, "Firestone - 2026-11-28 05.12.33"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(".")]
        [InlineData("..")]
        [InlineData("Firestone - 1/kept")]
        [InlineData("../Database")]
        [InlineData("/etc")]
        [InlineData("Firestone\0")]
        public void A_folder_name_that_lands_anywhere_else_gives_no_path(string? folderName)
        {
            _paths.GetExecutionFolderPath(folderName).ShouldBeNull();
        }

        // Windows drops a path's trailing dots and spaces, so the first three are the history itself
        // there, and a backslash or a drive is a path. macOS and Linux take all of them as names.
        [Theory]
        [InlineData("...")]
        [InlineData(" ")]
        [InlineData(".. ")]
        [InlineData(@"..\Database")]
        [InlineData(@"C:\Windows")]
        public void A_folder_name_that_Windows_reads_as_a_path_gives_no_path_there(string folderName)
        {
            Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows reads these as a path.");

            _paths.GetExecutionFolderPath(folderName).ShouldBeNull();
        }

        [Fact]
        public void A_screenshot_is_directly_inside_its_executions_folder()
        {
            _paths.GetExecutionScreenshotPath("Firestone - 1", "2 Check 104.12.jpg").ShouldBe(Path.Combine(_history, "Firestone - 1", "2 Check 104.12.jpg"));
        }

        [Theory]
        [InlineData("..", "2 Check 104.12.jpg")]
        [InlineData("Firestone - 1", null)]
        [InlineData("Firestone - 1", "")]
        [InlineData("Firestone - 1", "..")]
        [InlineData("Firestone - 1", "kept/2 Check 104.12.jpg")]
        [InlineData("Firestone - 1", "../Firestone - 2/2 Check 104.12.jpg")]
        [InlineData("Firestone - 1", "../../Database/StepinFlowSQLite.db")]
        public void A_screenshot_name_that_lands_anywhere_else_gives_no_path(string folderName, string? fileName)
        {
            _paths.GetExecutionScreenshotPath(folderName, fileName).ShouldBeNull();
        }

        [Fact]
        public void Looking_for_a_screenshot_or_a_pipe_makes_nothing()
        {
            _paths.GetExecutionFolderPath("Firestone - 1").ShouldNotBeNull();
            _paths.GetExecutionScreenshotPath("Firestone - 1", "2 Check 104.12.jpg").ShouldNotBeNull();
            _paths.GetPipePathRequest().ShouldNotBeEmpty();
            _paths.GetPipePathBroadcast().ShouldNotBeEmpty();

            Directory.Exists(_data).ShouldBeFalse();
        }
    }
}
