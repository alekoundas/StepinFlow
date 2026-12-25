using System.Net;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The button that takes the local model out of memory.</summary>
    public sealed class FreeAiLocalModelHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestModels _models;

        public FreeAiLocalModelHandlerTests()
        {
            _models = new TestModels(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Ollama_is_told_to_keep_it_no_longer()
        {
            await _models.StartOllamaAsync();
            _app.Web.Answers($"{TestModels.OLLAMA}/api/generate", HttpStatusCode.OK, "{}");

            (await _app.CallAsync<bool>("Ai.freeLocalModel")).ShouldBeTrue();

            _app.Web.Requests[^1].ShouldBe($$"""POST {{TestModels.OLLAMA}}/api/generate {"model":"{{TestModels.LOCAL}}","keep_alive":0}""");
        }

        [Fact]
        public async Task With_no_model_chosen_or_no_answer_it_was_not_freed()
        {
            (await _app.CallAsync<bool>("Ai.freeLocalModel")).ShouldBeFalse();
            _app.Web.Requests.ShouldBeEmpty();

            await _models.ChooseLocalAsync(TestModels.LOCAL);
            (await _app.CallAsync<bool>("Ai.freeLocalModel")).ShouldBeFalse();
        }
    }
}
