using System.Net;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The models Settings offers: what Ollama has downloaded, and the cloud's.</summary>
    public sealed class GetLookupAiModelsHandlerTests : IAsyncDisposable
    {
        private const string OLLAMA = "http://localhost:11434/api";

        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_downloaded_model_comes_with_what_keeps_it_from_being_used()
        {
            _app.Web
                .Answers($"{OLLAMA}/tags", HttpStatusCode.OK, """{"models":[{"name":"qwen3.5:4b"},{"name":"llama3:8b"}]}""")
                .Answers($"{OLLAMA}/show", HttpStatusCode.OK, """{"capabilities":["completion","tools"]}""");

            AiModelsDto models = await _app.CallAsync<AiModelsDto>("Lookup.aiModels");

            string blind = "Cannot see images, so it would never be shown a screenshot.";
            models.Models.Select(x => (x.Name, x.UnusableReason)).ShouldBe([("llama3:8b", blind), ("qwen3.5:4b", blind)]);
            models.CloudModels.ShouldNotBeEmpty();
            models.Error.ShouldBeEmpty();
        }

        [Fact]
        public async Task Without_Ollama_it_says_so_and_offers_the_clouds()
        {
            AiModelsDto models = await _app.CallAsync<AiModelsDto>("Lookup.aiModels");

            models.Models.ShouldBeEmpty();
            models.CloudModels.ShouldNotBeEmpty();
            models.Error.ShouldBe("Ollama did not answer. Check that it is installed and running, and that the address is right.");
        }
    }
}
