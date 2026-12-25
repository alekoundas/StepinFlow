using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos.FlowScript;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The editor's Script tab.</summary>
    public sealed class RenderFlowScriptHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_shows_the_flow_as_it_would_be_exported_and_writes_no_file()
        {
            FlowInput password = new FlowInput { Name = "password", IsSecret = true, SecretValue = "hunter2" };
            FlowStep wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", WaitForMilliseconds = 250 };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowInputs = [password] }, wait);

            string script = await _app.CallAsync<string>("FlowScript.render", flowId);

            script.ShouldContain("Claim rewards");
            script.ShouldContain("250ms");
            script.ShouldContain("password");
            script.ShouldNotContain("hunter2");
            (await _app.CallAsync<FlowScriptExportFolderDto>("FlowScript.getExportFolder")).Scripts.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_flow_that_is_gone_fails()
        {
            (await _app.FailedAsync("FlowScript.render", 99)).ShouldBe("There is no flow 99 to export.");
        }
    }
}
