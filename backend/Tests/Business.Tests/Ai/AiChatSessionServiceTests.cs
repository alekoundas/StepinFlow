using System.Net;
using Business.Ai;
using Core.Enums;
using Core.Models.Dtos;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai
{
    /// <summary>An answer goes on in the background and says how it goes by broadcast.</summary>
    public sealed class AiChatSessionServiceTests : IAsyncDisposable
    {
        private readonly TestServices _services = new TestServices();
        private readonly IAiChatSessionService _sessions;

        public AiChatSessionServiceTests()
        {
            _services.ChooseLocalModel("completion", "tools");
            _sessions = _services.Service<IAiChatSessionService>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private bool Start(string answerId)
        {
            return _sessions.Start(new AiChatRequestDto { AnswerId = answerId, Messages = [new AiChatMessageDto { Role = "user", Text = "Why did it fail?" }] });
        }

        private Task SaidAsync(string answerId, AiChatEventTypeEnum type)
        {
            return _services.Broadcasts.SentAsync(x => x is AiChatEventDto said && said.AnswerId == answerId && said.Type == type);
        }

        private List<AiChatEventDto> Said(string answerId)
        {
            lock (_services.Broadcasts.Sent)
                return _services.Broadcasts.Sent.Where(x => x.Type == BroadcastTypeEnum.AI_CHAT_EVENT).Select(x => (AiChatEventDto)x.Payload!).Where(x => x.AnswerId == answerId).ToList();
        }

        [Fact]
        public async Task Starting_comes_straight_back_and_the_answer_arrives_by_broadcast()
        {
            OllamaStream writing = _services.Ollama.StartsWriting();

            Start("a").ShouldBeTrue();
            await SaidAsync("a", AiChatEventTypeEnum.STARTED);

            await writing.WriteTextAsync("It failed.");
            writing.End();

            await SaidAsync("a", AiChatEventTypeEnum.DONE);
            Said("a")[^1].Text.ShouldBe("It failed.");
        }

        [Fact]
        public async Task The_same_answer_cannot_start_twice_while_it_is_going()
        {
            OllamaStream writing = _services.Ollama.StartsWriting();
            Start("a").ShouldBeTrue();

            Start("a").ShouldBeFalse();

            await writing.WriteTextAsync("It failed.");
            writing.End();
            await SaidAsync("a", AiChatEventTypeEnum.DONE);
        }

        // It is let go of right after its last word was told.
        [Fact]
        public async Task Once_it_is_over_the_same_answer_can_start_again()
        {
            Start("a").ShouldBeTrue();
            await SaidAsync("a", AiChatEventTypeEnum.DONE);
            _services.Broadcasts.Sent.Clear();

            SpinWait.SpinUntil(() => Start("a"), TimeSpan.FromSeconds(30)).ShouldBeTrue();
            await SaidAsync("a", AiChatEventTypeEnum.DONE);
        }

        [Fact]
        public async Task Two_conversations_can_be_answering_at_once()
        {
            OllamaStream first = _services.Ollama.StartsWriting();
            Start("a").ShouldBeTrue();
            await first.AskedAsync();

            Start("b").ShouldBeTrue();
            await SaidAsync("b", AiChatEventTypeEnum.DONE);
            Said("a").ShouldNotContain(x => x.Type == AiChatEventTypeEnum.DONE);

            await first.WriteTextAsync("It failed.");
            first.End();
            await SaidAsync("a", AiChatEventTypeEnum.DONE);
        }

        [Fact]
        public async Task Stop_ends_that_answer_and_no_other()
        {
            OllamaStream first = _services.Ollama.StartsWriting();
            Start("a");
            await first.AskedAsync();

            OllamaStream second = _services.Ollama.StartsWriting();
            Start("b");
            await second.AskedAsync();

            _sessions.Stop("a");
            await SaidAsync("a", AiChatEventTypeEnum.STOPPED);
            _services.Web.GivenUp.ShouldBe([$"POST {FakeOllama.ADDRESS}/api/chat"]);

            await second.WriteTextAsync("It failed.");
            second.End();
            await SaidAsync("b", AiChatEventTypeEnum.DONE);
            Said("a").ShouldNotContain(x => x.Type == AiChatEventTypeEnum.DONE || x.Type == AiChatEventTypeEnum.FAILED);
        }

        // It takes effect at once, not with the model's next word.
        [Fact]
        public async Task Stop_ends_an_answer_whose_model_has_gone_quiet_part_way()
        {
            OllamaStream writing = _services.Ollama.StartsWriting();
            Start("a");
            while (Said("a").All(x => x.Type != AiChatEventTypeEnum.TEXT))
            {
                await writing.WriteTextAsync("word ");
                await Task.Delay(10, Ct);
            }

            _sessions.Stop("a");

            await SaidAsync("a", AiChatEventTypeEnum.STOPPED);
            Said("a").ShouldNotContain(x => x.Type == AiChatEventTypeEnum.DONE || x.Type == AiChatEventTypeEnum.FAILED);
        }

        [Fact]
        public void Stopping_an_answer_that_never_started_does_nothing()
        {
            Should.NotThrow(() => _sessions.Stop("never-started"));
        }

        [Fact]
        public async Task A_model_that_cannot_be_reached_says_why()
        {
            OllamaStream writing = _services.Ollama.StartsWriting();
            Start("a");
            await writing.AskedAsync();

            writing.Break();
            await SaidAsync("a", AiChatEventTypeEnum.FAILED);

            AiChatEventDto failed = Said("a")[^1];
            (failed.Error, failed.ErrorDetail).ShouldBe(("The model could not be reached.", "The connection was lost."));
            _services.Log.Entries.ShouldHaveSingleItem().ShouldBe("Warning: The model could not be reached. The connection was lost.");
        }

        [Fact]
        public async Task A_model_too_big_for_this_machine_says_so_in_Ollama_s_words()
        {
            const string TOO_BIG = "model requires more system memory (9.1 GiB) than is available (4.0 GiB)";
            _services.Ollama.Refuses(HttpStatusCode.InternalServerError, TOO_BIG);

            Start("a");
            await SaidAsync("a", AiChatEventTypeEnum.FAILED);

            Said("a")[^1].ErrorDetail.ShouldBe(TOO_BIG);
        }

        // Ollama can only say so in the answer itself by then. What was written is no answer.
        [Fact]
        public async Task A_model_that_crashes_part_way_says_so_in_Ollama_s_words()
        {
            const string CRASHED = "llama runner process has terminated: signal: killed";
            OllamaStream writing = _services.Ollama.StartsWriting();
            Start("a");

            await writing.WriteTextAsync("The check read ");
            await writing.WriteLineAsync(new { error = CRASHED });
            writing.End();
            await SaidAsync("a", AiChatEventTypeEnum.FAILED);

            Said("a")[^1].ErrorDetail.ShouldBe(CRASHED);
            Said("a").ShouldNotContain(x => x.Type == AiChatEventTypeEnum.DONE);
        }
    }
}
