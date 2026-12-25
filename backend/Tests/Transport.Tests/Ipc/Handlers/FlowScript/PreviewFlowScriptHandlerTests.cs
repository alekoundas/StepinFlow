using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What importing a file would do. Its counts and warnings are FlowScriptService's to test.</summary>
    public sealed class PreviewFlowScriptHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_names_the_flow_it_would_replace_and_changes_nothing()
        {
            FlowStep wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", WaitForMilliseconds = 250 };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, wait);
            string path = (await _app.CallAsync<FlowScriptExportResultDto>("FlowScript.export", new FlowScriptExportRequestDto { FlowId = flowId })).ScriptPath;
            FlowStepDto changed = await _app.CallAsync<FlowStepDto>("FlowStep.get", wait.Id);
            changed.WaitForMilliseconds = 750;
            await _app.CallAsync<FlowStepDto>("FlowStep.update", changed);

            FlowScriptPreviewDto preview = await _app.CallAsync<FlowScriptPreviewDto>("FlowScript.preview", new FlowScriptImportRequestDto { ScriptPath = path });

            (preview.FlowName, preview.StepCount, preview.Target.FlowId, preview.Target.NameTaken).ShouldBe(("Claim rewards", 1, flowId, null));
            preview.Script.ShouldContain("250ms");
            preview.ReplacedScript.ShouldContain("750ms");
            (await _app.CallAsync<FlowStepDto>("FlowStep.get", wait.Id)).WaitForMilliseconds.ShouldBe(750);
        }

        [Fact]
        public async Task A_file_another_program_holds_is_refused()
        {
            string path = Path.Combine(_app.Paths.GetAppDataPath(), "held.sflw");
            await using FileStream held = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);

            (await _app.RefusedAsync("FlowScript.preview", new FlowScriptImportRequestDto { ScriptPath = path })).ShouldContain(path);
        }
    }
}
