using System.Net;
using Core.Models.Dtos;
using Tests.Shared;
using Tests.Shared.Fakes;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A model downloaded from Settings: started, watched, and its error dismissed.</summary>
    public sealed class DownloadAiModelHandlerTests : IAsyncDisposable
    {
        private const string PULL = $"{FakeOllama.ADDRESS}/api/pull";

        private readonly TestApp _app = new TestApp();

        public DownloadAiModelHandlerTests()
        {
            _app.Ollama.IsRunning = true;
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<AiModelDownloadEventDto?> StateAsync()
        {
            return _app.CallNullableAsync<AiModelDownloadEventDto>("Ai.getDownloadState");
        }

        private Task EndedAsync()
        {
            return _app.Broadcasts.SentAsync(x => x is AiModelDownloadEventDto { IsDone: true });
        }

        // It is cleared a moment after the event that says it is done.
        private async Task NothingLeftAsync()
        {
            while (await StateAsync() != null)
                await Task.Delay(1, TestToken.Ct);
        }

        [Fact]
        public async Task How_far_it_is_is_told_and_once_it_has_worked_there_is_nothing_left_to_say()
        {
            OllamaStream download = _app.Ollama.StartsDownloading();
            await _app.DoAsync("Ai.downloadModel", "gemma3:4b");

            await download.WriteLineAsync(new { status = "pulling manifest" });
            await download.WriteLineAsync(new { status = "pulling 8f14e45f", completed = 50, total = 200 });
            await download.WriteLineAsync(new { status = "success" });
            download.End();
            await EndedAsync();

            _app.Broadcasts.Sent.Select(x => x.Payload).Cast<AiModelDownloadEventDto>().Select(x => (x.Model, x.Status, x.Completed, x.Total, x.IsDone)).ShouldBe(
            [
                ("gemma3:4b", "pulling manifest", 0, 0, false),
                ("gemma3:4b", "pulling 8f14e45f", 50, 200, false),
                ("gemma3:4b", "success", 0, 0, true),
            ]);
            _app.Web.Requests.ShouldBe([$$"""POST {{PULL}} {"model":"gemma3:4b","stream":true}"""]);
            await NothingLeftAsync().WaitAsync(TimeSpan.FromSeconds(30), TestToken.Ct);
        }

        [Fact]
        public async Task One_at_a_time_and_one_under_way_cannot_be_dismissed()
        {
            OllamaStream download = _app.Ollama.StartsDownloading();
            await _app.DoAsync("Ai.downloadModel", "gemma3:4b");

            (await _app.RefusedAsync("Ai.downloadModel", TestModels.LOCAL)).ShouldBe("A model is already downloading. Wait for it to finish, then download the next.");
            await _app.DoAsync("Ai.clearDownloadState");
            AiModelDownloadEventDto? state = await StateAsync();
            (state?.Model, state?.Status, state?.IsDone).ShouldBe(("gemma3:4b", "starting", false));

            await download.WriteLineAsync(new { status = "success" });
            download.End();
            await EndedAsync();
            await _app.DoAsync("Ai.downloadModel", TestModels.LOCAL);
        }

        [Theory]
        [InlineData(HttpStatusCode.OK, """{"error":"pull model manifest: file does not exist"}""", "pull model manifest: file does not exist")]
        [InlineData(HttpStatusCode.OK, """{"status":"pulling manifest"}""", "The download ended without finishing. Check Ollama and try again.")]
        [InlineData(HttpStatusCode.InternalServerError, "", "The download stopped. Response status code does not indicate success: 500 (Internal Server Error).")]
        public async Task Why_it_failed_stays_until_it_is_dismissed(HttpStatusCode status, string body, string error)
        {
            _app.Web.Answers(PULL, status, body);
            await _app.DoAsync("Ai.downloadModel", "gemma3:4b");
            await EndedAsync();

            AiModelDownloadEventDto? state = await StateAsync();
            (state?.Model, state?.IsDone, state?.Error).ShouldBe(("gemma3:4b", true, error));

            await _app.DoAsync("Ai.clearDownloadState");
            (await StateAsync()).ShouldBeNull();
        }
    }
}
