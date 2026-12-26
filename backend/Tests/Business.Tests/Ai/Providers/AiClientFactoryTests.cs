using System.Net;
using Business.Ai.Providers;
using Core.Enums;
using Microsoft.Extensions.AI;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai.Providers
{
    /// <summary>Which model is asked. The cloud one's client is only looked at: a question would go to the real OpenAI.</summary>
    public sealed class AiClientFactoryTests : IAsyncDisposable
    {
        private readonly TestServices _services = new TestServices();
        private readonly AiClientFactory _factory;

        public AiClientFactoryTests()
        {
            _factory = new AiClientFactory(_services.Service<IAiProviderService>(), _services.Service<IHttpClientFactory>());
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        // Nothing is on without the local model, a cloud one included.
        [Fact]
        public async Task With_nothing_set_up_there_is_nobody_to_ask()
        {
            _services.ChooseLocalModel();
            _services.ChooseCloudModel(canSeeTheScreen: true);
            _services.Ollama.IsRunning = false;

            (await _factory.CreateAsync(Ct)).ShouldBeNull();
            (await _factory.CreateLocalAsync(Ct)).ShouldBeNull();
        }

        [Fact]
        public async Task The_local_model_is_asked_with_the_context_window_set()
        {
            _services.ChooseLocalModel();
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_CONTEXT_LENGTH, "8192");

            using IChatClient client = (await _factory.CreateAsync(Ct)).ShouldNotBeNull();
            ChatResponse response = await client.GetResponseAsync("Hello", cancellationToken: Ct);

            response.Text.ShouldBe("Done.");
            OllamaChat chat = _services.Ollama.Chats.ShouldHaveSingleItem();
            chat.Model.ShouldBe(TestServices.LOCAL_MODEL);
            chat.Request.GetProperty("options").GetProperty("num_ctx").GetInt32().ShouldBe(8192);
        }

        // The status page asks at an address of its own making, so it said that all was well.
        [Theory]
        [InlineData("http://localhost:11434/", "http://localhost:11434")]
        [InlineData("http://localhost:11434/v1", "http://localhost:11434")]
        [InlineData("http://localhost:11434/v1/", "http://localhost:11434")]
        [InlineData("http://localhost:11434/ollama", "http://localhost:11434/ollama")]
        [InlineData("http://localhost:11434/ollama/", "http://localhost:11434/ollama")]
        public async Task A_question_goes_where_the_model_was_found(string typed, string address)
        {
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, TestServices.LOCAL_MODEL);
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_URL, typed);
            _services.Web.Answers($"{address}/api/tags", HttpStatusCode.OK, $$"""{"models":[{"name":"{{TestServices.LOCAL_MODEL}}"}]}""");
            _services.Web.Answers($"{address}/api/chat", HttpStatusCode.OK, """{"message":{"role":"assistant","content":"It worked."},"done":true}""");

            using IChatClient client = (await _factory.CreateAsync(Ct)).ShouldNotBeNull();

            (await client.GetResponseAsync("Hello", cancellationToken: Ct)).Text.ShouldBe("It worked.");
        }

        [Fact]
        public async Task A_cloud_model_is_asked_in_its_place_and_never_where_only_the_local_one_may_be()
        {
            _services.ChooseLocalModel();
            _services.ChooseCloudModel(canSeeTheScreen: false);

            using IChatClient answering = (await _factory.CreateAsync(Ct)).ShouldNotBeNull();
            using IChatClient local = (await _factory.CreateLocalAsync(Ct)).ShouldNotBeNull();

            ChatClientMetadata cloud = answering.GetService<ChatClientMetadata>().ShouldNotBeNull();
            (cloud.ProviderName, cloud.ProviderUri?.Host, cloud.DefaultModelId).ShouldBe(("openai", "api.openai.com", TestServices.CLOUD_MODEL));

            await local.GetResponseAsync("Hello", cancellationToken: Ct);
            _services.Ollama.Chats.ShouldHaveSingleItem().Model.ShouldBe(TestServices.LOCAL_MODEL);
        }
    }
}
