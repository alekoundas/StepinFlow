using Core.Models.Database;
using Core.Paths;
using Tests.Shared;

namespace Business.Tests.Cleanup
{
    /// <summary>Executions with their screenshots on disk, in a history of the test's own.</summary>
    internal sealed class TestHistory : IDisposable
    {
        private readonly TestDatabase _database;

        public TestHistory(TestDatabase database)
        {
            _database = database;
        }

        // The history is a folder inside this one, so a name reaching outside it reaches nothing else.
        public PathService Paths { get; } = new PathService(Directory.CreateTempSubdirectory("stepinflow-cleanup-").FullName);

        public string FolderOf(string name)
        {
            return Path.Combine(Paths.GetExecutionHistoryDataPath(), name);
        }

        public List<string?> Folders()
        {
            return Directory.GetDirectories(Paths.GetExecutionHistoryDataPath()).Select(Path.GetFileName).Order().ToList();
        }

        /// <summary>An execution with one screenshot of three bytes.</summary>
        public int Save(int flowId, string folderName, bool isDeleted, int steps = 3)
        {
            Directory.CreateDirectory(FolderOf(folderName));
            File.WriteAllBytes(Path.Combine(FolderOf(folderName), "0 Find the button.jpg"), [1, 2, 3]);
            Execution execution = new Execution { FlowId = flowId, ScreenshotFolderName = folderName, IsDeleted = isDeleted };

            return _database.SaveExecution(execution, Enumerable.Range(0, steps).Select(x => new ExecutionStep { Name = "Find the button" }).ToArray());
        }

        public void Dispose()
        {
            Directory.Delete(Paths.GetAppDataPath(), recursive: true);
        }
    }
}
