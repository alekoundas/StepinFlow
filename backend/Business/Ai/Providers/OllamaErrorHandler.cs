using System.Text.Json;
using System.Text.Json.Serialization;

namespace Business.Ai.Providers
{
    /// <summary>
    /// Ollama writes why it refuses into its answer, where a caller that looks at the status number
    /// alone never sees it. Here that reason becomes the exception's message.
    /// </summary>
    internal sealed class OllamaErrorHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
                return response;

            string? reason = ReadReason(await response.Content.ReadAsStringAsync(cancellationToken));
            if (string.IsNullOrWhiteSpace(reason))
                return response;

            response.Dispose();
            throw new HttpRequestException(reason, null, response.StatusCode);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Null when it is not Ollama's own answer, such as the page of a proxy.
        private static string? ReadReason(string body)
        {
            try
            {
                return JsonSerializer.Deserialize<OllamaRefusal>(body)?.Error;
            }
            catch (JsonException)
            {
                return null;
            }
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class OllamaRefusal
        {
            [JsonPropertyName("error")]
            public string? Error { get; set; }
        }
    }
}
