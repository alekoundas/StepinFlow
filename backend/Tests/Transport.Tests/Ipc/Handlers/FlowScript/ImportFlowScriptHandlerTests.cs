using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A flow read from a file. What every line becomes is the golden flow's to test.</summary>
    public sealed class ImportFlowScriptHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task<string> ExportedAsync()
        {
            FlowStep wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", WaitForMilliseconds = 250 };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, wait);

            return (await _app.CallAsync<FlowScriptExportResultDto>("FlowScript.export", new FlowScriptExportRequestDto { FlowId = flowId })).ScriptPath;
        }

        [Fact]
        public async Task The_flow_with_the_files_id_is_replaced()
        {
            string path = await ExportedAsync();
            string script = await File.ReadAllTextAsync(path, TestToken.Ct);
            await File.WriteAllTextAsync(path, script.Replace("250ms", "750ms", StringComparison.Ordinal), TestToken.Ct);

            FlowScriptImportResultDto result = await _app.CallAsync<FlowScriptImportResultDto>("FlowScript.import", new FlowScriptImportRequestDto { ScriptPath = path });

            (result.IsSuccess, result.FlowName, result.StepCount, result.Validation?.HasErrors).ShouldBe((true, "Claim rewards", 1, false));
            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", result.FlowId);
            flow.Name.ShouldBe("Claim rewards");
            (await _app.CallAsync<string>("FlowScript.render", result.FlowId)).ShouldContain("750ms");
        }

        // The dialog puts each error beside its line, so a file that does not read is an answer.
        [Fact]
        public async Task A_file_that_does_not_read_or_is_not_there_says_what_is_wrong_with_it()
        {
            string path = await ExportedAsync();
            await File.AppendAllTextAsync(path, "\nSing a song\n", TestToken.Ct);

            FlowScriptImportResultDto unread = await _app.CallAsync<FlowScriptImportResultDto>("FlowScript.import", new FlowScriptImportRequestDto { ScriptPath = path });
            FlowScriptImportResultDto missing = await _app.CallAsync<FlowScriptImportResultDto>("FlowScript.import", new FlowScriptImportRequestDto { ScriptPath = path + "x" });

            unread.IsSuccess.ShouldBeFalse();
            unread.Errors.ShouldNotBeEmpty();
            missing.Errors.ShouldHaveSingleItem().Message.ShouldBe($"There is no file at {path}x.");
        }

        [Fact]
        public async Task A_file_another_program_holds_is_refused()
        {
            string path = await ExportedAsync();
            await using FileStream held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

            (await _app.RefusedAsync("FlowScript.import", new FlowScriptImportRequestDto { ScriptPath = path })).ShouldContain(path);
        }
    }
}
