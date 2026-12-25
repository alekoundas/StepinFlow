using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos.FlowScript;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A flow written to a file, with its pictures in a folder beside it.</summary>
    public sealed class ExportFlowScriptHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly int _flowId;

        public ExportFlowScriptHandlerTests()
        {
            Flow flow = new Flow { Name = "Claim: rewards?" };
            FlowTemplate chest = new FlowTemplate { Flow = flow, Name = "template-aaaaa.png", TemplateImage = _app.Png(TestPicture.Noise(20, 20)) };
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find", FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = chest }] };
            _flowId = _app.Database.SaveFlow(flow, search);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_goes_to_the_apps_own_folder_unless_told_otherwise()
        {
            string elsewhere = Path.Combine(_app.Paths.GetAppDataPath(), "Elsewhere");
            FlowScriptExportFolderDto folder = await _app.CallAsync<FlowScriptExportFolderDto>("FlowScript.getExportFolder");

            FlowScriptExportResultDto usual = await _app.CallAsync<FlowScriptExportResultDto>("FlowScript.export", new FlowScriptExportRequestDto { FlowId = _flowId });
            FlowScriptExportResultDto chosen = await _app.CallAsync<FlowScriptExportResultDto>("FlowScript.export", new FlowScriptExportRequestDto { FlowId = _flowId, FolderPath = elsewhere });

            Path.GetDirectoryName(usual.ScriptPath).ShouldBe(folder.FolderPath);
            Path.GetDirectoryName(chosen.ScriptPath).ShouldBe(elsewhere);
        }

        // A name no file can have loses what a file's name cannot hold.
        [Fact]
        public async Task The_file_holds_the_script_shown_and_the_folder_its_pictures()
        {
            FlowScriptExportResultDto export = await _app.CallAsync<FlowScriptExportResultDto>("FlowScript.export", new FlowScriptExportRequestDto { FlowId = _flowId });

            Path.GetFileName(export.ScriptPath).ShouldNotContain("?");
            export.Script.ShouldBe(await _app.CallAsync<string>("FlowScript.render", _flowId));
            (await File.ReadAllTextAsync(export.ScriptPath, TestToken.Ct)).ReplaceLineEndings("\n").ShouldBe(export.Script.ReplaceLineEndings("\n"));
            export.TemplateCount.ShouldBe(1);
            Directory.EnumerateFiles(export.TemplateFolderPath).Select(x => Path.GetFileName(x)).ShouldBe(["template-aaaaa.png"]);
        }

        [Fact]
        public async Task A_flow_that_is_gone_and_a_folder_that_cannot_be_written_say_why()
        {
            string file = Path.Combine(_app.Paths.GetAppDataPath(), "a file");
            await File.WriteAllTextAsync(file, string.Empty, TestToken.Ct);

            (await _app.RefusedAsync("FlowScript.export", new FlowScriptExportRequestDto { FlowId = 99 })).ShouldBe("There is no flow 99 to export.");
            (await _app.RefusedAsync("FlowScript.export", new FlowScriptExportRequestDto { FlowId = _flowId, FolderPath = file })).ShouldContain(file);
        }
    }
}
