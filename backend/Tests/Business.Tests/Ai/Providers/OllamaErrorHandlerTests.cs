using System.Net;
using Business.Ai.Providers;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai.Providers
{
    /// <summary>What Ollama says when it refuses. A status number alone tells a person nothing.</summary>
    public sealed class OllamaErrorHandlerTests : IDisposable
    {
        private const string CHAT = $"{FakeOllama.ADDRESS}/api/chat";

        private readonly FakeWeb _web = new FakeWeb();
        private readonly HttpClient _client;

        public OllamaErrorHandlerTests()
        {
            _client = new HttpClient(new OllamaErrorHandler { InnerHandler = _web });
        }

        public void Dispose()
        {
            _client.Dispose();
        }

        [Theory]
        [InlineData(HttpStatusCode.BadRequest, """{"error":"invalid model name"}""", "invalid model name")]
        [InlineData(HttpStatusCode.Unauthorized, """{"error":"unauthorized","signin_url":"https://ollama.example/connect"}""", "unauthorized")]
        [InlineData(HttpStatusCode.NotFound, """{"error":"model 'qwen99:1b' not found"}""", "model 'qwen99:1b' not found")]
        [InlineData(HttpStatusCode.InternalServerError, """{"error":"model requires more system memory (9.1 GiB) than is available (4.0 GiB)"}""", "model requires more system memory (9.1 GiB) than is available (4.0 GiB)")]
        public async Task A_refusal_is_said_in_Ollama_s_words(HttpStatusCode status, string body, string words)
        {
            _web.Answers(CHAT, status, body);

            HttpRequestException refused = await Should.ThrowAsync<HttpRequestException>(() => _client.GetAsync(CHAT, Ct));

            (refused.StatusCode, refused.Message).ShouldBe((status, words));
        }

        [Fact]
        public async Task A_refusal_is_let_go_of_once_it_is_read()
        {
            using HttpResponseMessage refusal = new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("""{"error":"model 'qwen99:1b' not found"}""") };
            _web.AnswersWith(CHAT, _ => Task.FromResult(refusal));

            await Should.ThrowAsync<HttpRequestException>(() => _client.GetAsync(CHAT, Ct));

            await Should.ThrowAsync<ObjectDisposedException>(() => refusal.Content.ReadAsStringAsync(Ct));
        }

        [Theory]
        [InlineData("")]
        [InlineData("null")]
        [InlineData("[]")]
        [InlineData("<html>Bad gateway</html>")]
        [InlineData("""{"message":"Bad gateway"}""")]
        [InlineData("""{"error":" "}""")]
        [InlineData("""{"error":{"message":"Bad gateway"}}""")]
        public async Task An_answer_without_such_words_is_passed_on_as_it_came(string body)
        {
            _web.Answers(CHAT, HttpStatusCode.BadGateway, body);

            using HttpResponseMessage response = await _client.GetAsync(CHAT, Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
            (await response.Content.ReadAsStringAsync(Ct)).ShouldBe(body);
        }

        // An answer comes a few words at a time. Read to its end here, it would be shown all at once.
        [Fact]
        public async Task An_answer_that_goes_well_is_passed_on_before_its_last_word()
        {
            OllamaStream writing = new OllamaStream();
            _web.AnswersWith(CHAT, _ => writing.AnswerAsync());
            await writing.WriteTextAsync("The flow ");

            using HttpResponseMessage response = await _client.GetAsync(CHAT, HttpCompletionOption.ResponseHeadersRead, Ct);

            response.IsSuccessStatusCode.ShouldBeTrue();
            writing.End();
        }
    }
}
