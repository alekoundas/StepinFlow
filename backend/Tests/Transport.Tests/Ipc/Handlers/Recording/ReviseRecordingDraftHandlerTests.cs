using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Check page's "Ask for changes".</summary>
    public sealed class ReviseRecordingDraftHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestModels _models;
        private readonly int _flowId;

        public ReviseRecordingDraftHandlerTests()
        {
            _models = new TestModels(_app);
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Buy" }, new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", WaitForMilliseconds = 100 });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task<FlowGenerationResultDto> RevisedAsync(string changes)
        {
            await _app.DoAsync("Recording.reviseDraft", new RecordingDraftRevisionDto { FlowId = _flowId, Changes = changes });
            await _app.Broadcasts.SentAsync(x => x is FlowGenerationProgressDto { State: FlowGenerationStateEnum.DONE });

            return await _app.CallAsync<FlowGenerationResultDto>("Recording.getGeneratedDraft");
        }

        [Fact]
        public async Task The_flow_is_what_the_model_made_of_it()
        {
            string script = await _app.CallAsync<string>("FlowScript.render", _flowId);
            await _models.StartOllamaAsync("completion", "tools");
            _app.Ollama.SaysJson(new { script = script.Replace("100ms", "250ms", StringComparison.Ordinal), notes = new[] { "It waits longer." }, inputRenames = Array.Empty<object>() });

            FlowGenerationResultDto revised = await RevisedAsync("Wait a little longer.");

            (revised.IsModelDraft, revised.Reason).ShouldBe((true, ""));
            revised.Notes.ShouldBe(["It waits longer."]);
            revised.Draft.ShouldBe(script);
            (await _app.CallAsync<string>("FlowScript.render", _flowId)).ShouldContain("250ms");
            _app.Ollama.Chats.ShouldHaveSingleItem().Messages.ShouldHaveSingleItem().Text.ShouldContain("Wait a little longer.");
        }

        [Fact]
        public async Task An_answer_that_is_no_script_leaves_the_flow_as_it_was()
        {
            await _models.StartOllamaAsync("completion", "tools");
            _app.Ollama.Says("I cannot do that.");

            FlowGenerationResultDto revised = await RevisedAsync("Sing.");

            (revised.IsModelDraft, revised.Attempts).ShouldBe((false, 3));
            revised.Reason.ShouldBe("No answer from the model read cleanly in 3 attempts, so the flow is as it was.");
            (await _app.CallAsync<string>("FlowScript.render", _flowId)).ShouldContain("100ms");
        }

        [Fact]
        public async Task Without_anything_to_change_it_is_refused()
        {
            (await _app.RefusedAsync("Recording.reviseDraft", new RecordingDraftRevisionDto { FlowId = _flowId, Changes = " " })).ShouldBe("Write what should change first.");
        }
    }
}
