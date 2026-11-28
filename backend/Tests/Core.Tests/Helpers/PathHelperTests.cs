using Core.Helpers;

namespace Core.Tests.Helpers
{
    /// <summary>
    /// An execution's folder and screenshot names come from the database, so a name becomes a path
    /// only when it lands directly inside the folder before it. Nothing here touches the disk.
    /// </summary>
    public sealed class PathHelperTests
    {
        private static readonly string HISTORY = Path.Combine(Path.GetTempPath(), "stepinflow-paths", "Execution History");

        [Fact]
        public void An_executions_folder_is_directly_inside_the_history()
        {
            PathHelper.GetExecutionFolderPath(HISTORY, "Firestone - 2026-11-28 05.12.33").ShouldBe(Path.Combine(HISTORY, "Firestone - 2026-11-28 05.12.33"));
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
            PathHelper.GetExecutionFolderPath(HISTORY, folderName).ShouldBeNull();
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

            PathHelper.GetExecutionFolderPath(HISTORY, folderName).ShouldBeNull();
        }

        [Fact]
        public void A_screenshot_is_directly_inside_its_executions_folder()
        {
            PathHelper.GetExecutionScreenshotPath(HISTORY, "Firestone - 1", "2 Check 104.12.jpg").ShouldBe(Path.Combine(HISTORY, "Firestone - 1", "2 Check 104.12.jpg"));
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
            PathHelper.GetExecutionScreenshotPath(HISTORY, folderName, fileName).ShouldBeNull();
        }
    }
}
