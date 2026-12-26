using System.ClientModel;

using Business.Ai.Helpers;
using Core.Enums;
using Core.Models.Business;

using Microsoft.Extensions.AI;

using OllamaSharp;
using OpenAI;

namespace Business.Ai.Providers
{
    /// <summary>
    /// Turns the settings into a client: the cloud model's once it is complete, Ollama's otherwise.
    ///
    /// Local and cloud were the same client with a different address for a while, because Ollama
    /// serves an OpenAI compatible api. That endpoint gives no way to set the context window and
    /// reloads the model at its own 4096 default, which is not enough to hold the system prompt,
    /// the tool schemas and a screenshot at the same time. So Ollama gets its own client, talking
    /// to its native api, and everything above this class still only ever sees an IChatClient.
    /// </summary>
    internal sealed class AiClientFactory : IAiClientFactory
    {
        private readonly IAiProviderService _providerService;
        private readonly IHttpClientFactory _httpClientFactory;

        public AiClientFactory(IAiProviderService providerService, IHttpClientFactory httpClientFactory)
        {
            _providerService = providerService;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<IChatClient?> CreateAsync(CancellationToken ct = default)
        {
            AiSettings? settings = await _providerService.ReadAsync(ct);
            if (settings == null)
                return null;

            if (settings.CloudProvider == AiCloudProviderEnum.NONE)
                return await OllamaClientAsync(settings, ct);

            OpenAIClientOptions options = new OpenAIClientOptions();
            OpenAIClient client = new OpenAIClient(new ApiKeyCredential(settings.ApiKey), options);

            return client.GetChatClient(settings.CloudModel).AsIChatClient();
        }

        public async Task<IChatClient?> CreateLocalAsync(CancellationToken ct = default)
        {
            AiSettings? settings = await _providerService.ReadAsync(ct);
            if (settings == null)
                return null;

            return await OllamaClientAsync(settings, ct);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<IChatClient> OllamaClientAsync(AiSettings settings, CancellationToken ct)
        {
            int contextLength = await _providerService.GetOllamaContextLengthAsync(ct);

            // From the factory, so it connects the way OllamaConnectionHelper does and keeps its connection.
            HttpClient httpClient = _httpClientFactory.CreateClient(nameof(AiClientFactory));
            httpClient.BaseAddress = OllamaUrlHelper.ToBaseAddress(settings.OllamaUrl);
            OllamaApiClient ollama = new OllamaApiClient(httpClient, settings.OllamaModel);

            return new OllamaContextChatClient(ollama, contextLength);
        }
    }
}
