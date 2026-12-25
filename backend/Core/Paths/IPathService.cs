namespace Core.Paths
{
    /// <summary>
    /// Where StepinFlow keeps its own folders and files.
    /// </summary>
    public interface IPathService
    {
        string GetAppDataPath();
        string GetDatabaseFilePath();
        string GetAiDocumentsIndexDataPath();
        string GetAiModelsPath();
        string GetOcrReadersPath();
        string GetTempDataPath();
        string GetExportDataPath();
        string GetRepositoryPath();

        string GetExecutionHistoryDataPath();
        string GetExecutionFolderName(string flowName, DateTime startedOn);
        string? GetExecutionFolderPath(string? folderName);
        string? GetExecutionScreenshotPath(string? folderName, string? fileName);

        string GetPipePathBroadcast();
        string GetPipePathRequest();
    }
}
