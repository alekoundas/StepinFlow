namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Whether a page can offer what needs a model.</summary>
    public sealed class GetAiStatusHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestModels _models;

        public GetAiStatusHandlerTests()
        {
            _models = new TestModels(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_is_on_once_Ollama_answers_with_the_model_chosen()
        {
            await _models.StartOllamaAsync();

            (await _app.CallAsync<bool>("Ai.getStatus")).ShouldBeTrue();
        }

        [Fact]
        public async Task Without_a_choice_without_Ollama_or_without_the_download_it_is_off()
        {
            _app.Ollama.IsRunning = true;
            _app.Ollama.Has(TestModels.LOCAL);
            (await _app.CallAsync<bool>("Ai.getStatus")).ShouldBeFalse();

            await _models.ChooseLocalAsync("gemma3:4b");
            (await _app.CallAsync<bool>("Ai.getStatus")).ShouldBeFalse();
        }

        // The cloud model answers in the local one's place, never without it.
        [Fact]
        public async Task A_cloud_model_alone_does_not_turn_it_on()
        {
            await _models.ChooseCloudAsync(canSeeTheScreen: true);

            (await _app.CallAsync<bool>("Ai.getStatus")).ShouldBeFalse();
        }
    }
}
