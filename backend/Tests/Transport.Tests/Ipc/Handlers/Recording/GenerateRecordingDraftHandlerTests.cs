using Core.Enums;
using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>
    /// Review's button with a model: it names the steps and says what to check. It is started, sent once
    /// the tester has read what a cloud model would get, or cancelled, and asked for once it is done.
    /// </summary>
    public sealed class GenerateRecordingDraftHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;
        private readonly TestModels _models;

        public GenerateRecordingDraftHandlerTests()
        {
            _recording = new TestRecording(_app);
            _models = new TestModels(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task ReachedAsync(FlowGenerationStateEnum state, FlowGenerationStageEnum stage)
        {
            return _app.Broadcasts.SentAsync(x => x is FlowGenerationProgressDto progress && progress.State == state && progress.Stage == stage);
        }

        private async Task<FlowGenerationResultDto> GeneratedAsync()
        {
            await ReachedAsync(FlowGenerationStateEnum.DONE, FlowGenerationStageEnum.NONE);

            return await _app.CallAsync<FlowGenerationResultDto>("Recording.getGeneratedDraft");
        }

        private void SayNames()
        {
            _models.SaysJson(new { steps = new[] { new { id = "S1", name = "Press the checkout button", comment = "Opens the payment.", notFound = "" } }, questions = Array.Empty<string>(), notes = new[] { "Look at the amount." } });
        }

        [Fact]
        public async Task The_models_words_are_in_the_flow()
        {
            await _models.StartOllamaAsync("completion", "tools");
            SayNames();
            int flowId = await _recording.SetUpAsync();
            await _recording.RecordAsync(flowId);

            await _app.DoAsync("Recording.generateDraft", flowId);
            FlowGenerationResultDto generated = await GeneratedAsync();

            (generated.IsModelDraft, generated.Import.IsSuccess, generated.Reason).ShouldBe((true, true, ""));
            generated.Notes.ShouldBe(["Look at the amount."]);
            generated.Script.ShouldContain("Press the checkout button");
            generated.Script.ShouldBe(await _app.CallAsync<string>("FlowScript.render", flowId));
        }

        [Fact]
        public async Task Without_a_model_the_plain_draft_is_saved_and_says_why()
        {
            int flowId = await _recording.SetUpAsync();
            await _recording.RecordAsync(flowId);

            await _app.DoAsync("Recording.generateDraft", flowId);
            FlowGenerationResultDto generated = await GeneratedAsync();

            (generated.IsModelDraft, generated.Import.IsSuccess).ShouldBe((false, true));
            generated.Reason.ShouldBe("AI is off until Ollama is running on this machine with a model downloaded. Choose the model in Settings.");
        }

        [Fact]
        public async Task Before_it_is_ready_and_reviewed_it_is_refused()
        {
            int flowId = await _recording.SetUpAsync();
            (await _app.RefusedAsync("Recording.generateDraft", flowId)).ShouldBe("The recording is not ready yet.");

            await _recording.StartAsync(flowId);
            await _recording.StopAsync();
            (await _app.RefusedAsync("Recording.generateDraft", flowId)).ShouldBe("Review the recording first.");
        }

        // The cloud model is turned off while it waits, so the local one is sent it.
        [Fact]
        public async Task What_was_read_off_the_screen_waits_until_it_is_sent()
        {
            await _models.StartOllamaAsync("completion", "tools");
            SayNames();
            await _models.ChooseCloudAsync(canSeeTheScreen: true);
            int flowId = await _recording.SetUpAsync();
            await _recording.RecordAsync(flowId);

            await _app.DoAsync("Recording.generateDraft", flowId);
            await ReachedAsync(FlowGenerationStateEnum.GENERATING, FlowGenerationStageEnum.WAITING_TO_SEND);
            (await _app.RefusedAsync("Recording.generateDraft", flowId)).ShouldBe("The flow is already being generated.");
            (await _app.CallNullableAsync<FlowGenerationResultDto>("Recording.getGeneratedDraft")).ShouldBeNull();
            await _models.LeaveCloudAsync();
            await _app.DoAsync("Recording.sendDraftRequest");

            (await GeneratedAsync()).IsModelDraft.ShouldBeTrue();
        }

        [Fact]
        public async Task Cancelled_it_saves_nothing_and_there_is_nothing_left_to_send()
        {
            await _models.StartOllamaAsync("completion", "tools");
            await _models.ChooseCloudAsync(canSeeTheScreen: true);
            int flowId = await _recording.SetUpAsync();
            await _recording.RecordAsync(flowId);
            string before = await _app.CallAsync<string>("FlowScript.render", flowId);
            await _app.DoAsync("Recording.generateDraft", flowId);
            await ReachedAsync(FlowGenerationStateEnum.GENERATING, FlowGenerationStageEnum.WAITING_TO_SEND);

            await _app.DoAsync("Recording.cancelDraftGeneration");

            (await _app.CallNullableAsync<FlowGenerationResultDto>("Recording.getGeneratedDraft")).ShouldBeNull();
            (await _app.RefusedAsync("Recording.sendDraftRequest")).ShouldBe("No request is waiting to be sent.");
            (await _app.CallAsync<string>("FlowScript.render", flowId)).ShouldBe(before);
            _app.Web.Requests.ShouldNotContain(x => x.Contains("/api/chat", StringComparison.Ordinal));
        }
    }
}
