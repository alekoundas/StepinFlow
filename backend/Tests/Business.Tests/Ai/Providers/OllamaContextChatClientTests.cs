using System.Text.Json;
using Business.Ai.Providers;
using Microsoft.Extensions.AI;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai.Providers
{
    /// <summary>
    /// What Ollama has to be told each time: how much the model may hold, and not to think first,
    /// which spends its whole answer on thinking.
    /// </summary>
    public sealed class OllamaContextChatClientTests : IAsyncDisposable
    {
        private readonly TestServices _services = new TestServices();

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private async Task<IChatClient> ClientAsync()
        {
            _services.ChooseLocalModel("completion", "tools");
            IChatClient client = (await _services.Service<IAiClientFactory>().CreateAsync(Ct)).ShouldNotBeNull();

            return client.ShouldBeOfType<OllamaContextChatClient>();
        }

        private void ShouldHaveBeenTold(int window)
        {
            JsonElement request = _services.Ollama.Chats.ShouldHaveSingleItem().Request;

            request.GetProperty("options").GetProperty("num_ctx").GetInt32().ShouldBe(window);
            request.GetProperty("think").GetBoolean().ShouldBeFalse();
        }

        [Fact]
        public async Task An_answer_given_whole_is_asked_for_with_both()
        {
            using IChatClient client = await ClientAsync();

            await client.GetResponseAsync("Hello", cancellationToken: Ct);

            ShouldHaveBeenTold(32768);
        }

        [Fact]
        public async Task An_answer_given_piece_by_piece_is_asked_for_with_both()
        {
            using IChatClient client = await ClientAsync();
            _services.Ollama.Says("One ", "two.");

            List<string> pieces = new List<string>();
            await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync("Hello", cancellationToken: Ct))
                pieces.Add(update.Text);

            string.Concat(pieces).ShouldBe("One two.");
            ShouldHaveBeenTold(32768);
        }

        // The tool loop asks again and again with the same options.
        [Fact]
        public async Task What_the_caller_asked_for_goes_along_and_its_options_stay_its_own()
        {
            using IChatClient client = await ClientAsync();
            AdditionalPropertiesDictionary own = new AdditionalPropertiesDictionary { ["num_ctx"] = 1 };
            ChatOptions options = new ChatOptions { MaxOutputTokens = 60, Temperature = 0, AdditionalProperties = own };

            await client.GetResponseAsync("Hello", options, Ct);

            ShouldHaveBeenTold(32768);
            JsonElement sent = _services.Ollama.Chats[0].Request.GetProperty("options");
            sent.GetProperty("num_predict").GetInt32().ShouldBe(60);
            sent.GetProperty("temperature").GetSingle().ShouldBe(0);
            options.AdditionalProperties.ShouldBeSameAs(own);
            own.ShouldHaveSingleItem().Value.ShouldBe(1);
        }
    }
}
