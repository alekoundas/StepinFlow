using System.Net;
using Business.Ai.AiModels;
using Core.Enums;
using Core.Models.Dtos;
using Tests.Shared.Fakes;

namespace Business.Tests.Ai.AiModels
{
    /// <summary>One download at a time, which goes on whatever page is open and says how far it is.</summary>
    public sealed class AiModelDownloadServiceTests : IAsyncDisposable
    {
        private const string MODEL = TestServices.LOCAL_MODEL;

        private readonly TestServices _services = new TestServices();
        private readonly IAiModelDownloadService _downloads;

        public AiModelDownloadServiceTests()
        {
            _downloads = _services.Service<IAiModelDownloadService>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private bool Start(string model = MODEL)
        {
            return _downloads.Start(model, FakeOllama.ADDRESS);
        }

        private Task SaidAsync(Func<AiModelDownloadEventDto, bool> match)
        {
            return _services.Broadcasts.SentAsync(x => x is AiModelDownloadEventDto said && match(said));
        }

        private List<AiModelDownloadEventDto> Said()
        {
            lock (_services.Broadcasts.Sent)
                return _services.Broadcasts.Sent.Where(x => x.Type == BroadcastTypeEnum.AI_MODEL_DOWNLOAD_EVENT).Select(x => (AiModelDownloadEventDto)x.Payload!).ToList();
        }

        // The end of a download is written after it was said, so a test that starts another waits for it.
        private void ShouldBeForgotten()
        {
            SpinWait.SpinUntil(() => _downloads.Current == null, TimeSpan.FromSeconds(30)).ShouldBeTrue();
        }

        // ================================================================
        // Going well
        // ================================================================

        [Fact]
        public async Task A_download_says_how_far_it_is_until_the_model_is_there()
        {
            _downloads.Current.ShouldBeNull();
            Start().ShouldBeTrue();

            await SaidAsync(x => x.IsDone);

            List<AiModelDownloadEventDto> said = Said();
            said.Select(x => (x.Status, x.Completed, x.Total)).ShouldBe(
            [
                ("pulling manifest", 0, 0),
                ("pulling 81fb60c7daa8", 0, 3_300_000_000),
                ("pulling 81fb60c7daa8", 3_300_000_000, 3_300_000_000),
                ("verifying sha256 digest", 0, 0),
                ("writing manifest", 0, 0),
                ("success", 0, 0),
            ]);
            said.ShouldAllBe(x => x.Model == MODEL && x.Error.Length == 0);
            said.Count(x => x.IsDone).ShouldBe(1);
        }

        // The model standing in the list says it worked.
        [Fact]
        public async Task One_that_is_finished_is_forgotten_by_itself()
        {
            Start();
            await SaidAsync(x => x.IsDone);

            ShouldBeForgotten();
        }

        [Fact]
        public async Task A_page_opened_meanwhile_sees_how_far_it_is()
        {
            OllamaStream stream = _services.Ollama.StartsDownloading();
            Start();

            AiModelDownloadEventDto starting = _downloads.Current.ShouldNotBeNull();
            (starting.Model, starting.Status, starting.IsDone).ShouldBe((MODEL, "starting", false));

            await stream.WriteLineAsync(new { status = "pulling 81fb60c7daa8", total = 100, completed = 40 });
            await SaidAsync(x => x.Completed == 40);

            AiModelDownloadEventDto going = _downloads.Current.ShouldNotBeNull();
            (going.Completed, going.Total, going.IsDone).ShouldBe((40, 100, false));

            await stream.WriteLineAsync(new { status = "success" });
            stream.End();
            ShouldBeForgotten();
        }

        // ================================================================
        // One at a time
        // ================================================================

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public void A_download_without_a_name_does_not_start(string model)
        {
            Start(model).ShouldBeFalse();

            _downloads.Current.ShouldBeNull();
            _services.Web.Requests.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_second_one_is_refused_and_no_page_can_dismiss_the_first()
        {
            OllamaStream stream = _services.Ollama.StartsDownloading();
            Start();

            Start("qwen3.5:9b").ShouldBeFalse();
            _downloads.Clear();
            _downloads.Current.ShouldNotBeNull().Model.ShouldBe(MODEL);

            await stream.WriteLineAsync(new { status = "success" });
            stream.End();
            ShouldBeForgotten();

            Start("qwen3.5:9b").ShouldBeTrue();
        }

        // ================================================================
        // Going wrong
        // ================================================================

        [Fact]
        public async Task A_name_Ollama_cannot_find_ends_with_its_own_words_until_a_page_dismisses_them()
        {
            OllamaStream stream = _services.Ollama.StartsDownloading();
            Start("qwen99:1b");

            await stream.WriteLineAsync(new { status = "pulling manifest" });
            await stream.WriteLineAsync(new { error = "pull model manifest: file does not exist" });
            await SaidAsync(x => x.IsDone);

            AiModelDownloadEventDto failed = _downloads.Current.ShouldNotBeNull();
            (failed.Model, failed.IsDone, failed.Error).ShouldBe(("qwen99:1b", true, "pull model manifest: file does not exist"));

            _downloads.Clear();
            _downloads.Current.ShouldBeNull();
        }

        // Correcting the name is the next thing a person does.
        [Fact]
        public async Task Another_one_can_start_after_a_failed_one()
        {
            OllamaStream stream = _services.Ollama.StartsDownloading();
            Start("qwen99:1b");
            await stream.WriteLineAsync(new { error = "pull model manifest: file does not exist" });
            await SaidAsync(x => x.IsDone);

            Start().ShouldBeTrue();
        }

        [Fact]
        public async Task One_that_ends_before_it_is_finished_says_so()
        {
            OllamaStream stream = _services.Ollama.StartsDownloading();
            Start();

            await stream.WriteLineAsync(new { status = "pulling manifest" });
            stream.End();
            await SaidAsync(x => x.IsDone);

            _downloads.Current.ShouldNotBeNull().Error.ShouldBe("The download ended without finishing. Check Ollama and try again.");
        }

        [Fact]
        public async Task A_lost_connection_says_why()
        {
            OllamaStream stream = _services.Ollama.StartsDownloading();
            Start();

            await stream.WriteLineAsync(new { status = "pulling manifest" });
            stream.Break();
            await SaidAsync(x => x.IsDone);

            _downloads.Current.ShouldNotBeNull().Error.ShouldBe("The download stopped. The connection was lost.");
            _services.Log.Entries.ShouldHaveSingleItem().ShouldStartWith($"Warning: Could not download the model {MODEL}.");
        }

        [Fact]
        public async Task A_name_Ollama_refuses_at_once_ends_with_its_own_words_too()
        {
            _services.Web.Answers($"{FakeOllama.ADDRESS}/api/pull", HttpStatusCode.BadRequest, """{"error":"invalid model name"}""");
            Start("qwen 3.5");

            await SaidAsync(x => x.IsDone);

            _downloads.Current.ShouldNotBeNull().Error.ShouldBe("The download stopped. invalid model name");
        }

        [Fact]
        public async Task Ollama_not_running_is_said_too()
        {
            _services.Ollama.IsRunning = false;
            Start();

            await SaidAsync(x => x.IsDone);

            _downloads.Current.ShouldNotBeNull().Error.ShouldBe("The download stopped. Nothing answered at localhost:11434.");
        }

        [Fact]
        public async Task A_line_that_says_nothing_is_passed_over()
        {
            _services.Web.Answers($"{FakeOllama.ADDRESS}/api/pull", _ => Task.FromResult("\n  \nnull\n{\"status\":\"SUCCESS\"}\n"));
            Start();

            await SaidAsync(x => x.IsDone);

            Said().ShouldHaveSingleItem().Error.ShouldBeEmpty();
        }
    }
}
