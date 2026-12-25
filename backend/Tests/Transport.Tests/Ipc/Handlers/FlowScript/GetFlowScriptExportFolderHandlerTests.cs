using Core.Models.Database;
using Core.Models.Dtos.FlowScript;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Where exports go, and what is there, as the import dialog opens.</summary>
    public sealed class GetFlowScriptExportFolderHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // The file dialog opens in it.
        [Fact]
        public async Task It_is_there_before_the_first_export()
        {
            FlowScriptExportFolderDto folder = await _app.CallAsync<FlowScriptExportFolderDto>("FlowScript.getExportFolder");

            Directory.Exists(folder.FolderPath).ShouldBeTrue();
            folder.FolderPath.ShouldBe(_app.Paths.GetExportDataPath());
            folder.Scripts.ShouldBeEmpty();
        }

        [Fact]
        public async Task The_scripts_in_it_come_the_newest_first()
        {
            string old = await ExportAsync("Old");
            await ExportAsync("New");
            File.SetLastWriteTimeUtc(old, File.GetLastWriteTimeUtc(old).AddDays(-1));

            FlowScriptExportFolderDto folder = await _app.CallAsync<FlowScriptExportFolderDto>("FlowScript.getExportFolder");

            folder.Scripts.Select(x => (x.FileName, x.TemplateCount)).ShouldBe([("New.sflw", 0), ("Old.sflw", 0)]);
            folder.Scripts[1].Path.ShouldBe(old);
        }

        private async Task<string> ExportAsync(string name)
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = name });

            return (await _app.CallAsync<FlowScriptExportResultDto>("FlowScript.export", new FlowScriptExportRequestDto { FlowId = flowId })).ScriptPath;
        }
    }
}
