using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A question to Ask AI: started here, its answer told piece by piece, and stopped when asked to.</summary>
    public sealed class AskAiHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestModels _models;

        public AskAiHandlerTests()
        {
            _models = new TestModels(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private static AiChatRequestDto Question(string text)
        {
            return new AiChatRequestDto { AnswerId = "a1", Messages = [new AiChatMessageDto { Role = "user", Text = text }] };
        }

        // What was told about the answer once it has come this far.
        private async Task<List<AiChatEventDto>> ToldUntilAsync(AiChatEventTypeEnum type)
        {
            await _app.Broadcasts.SentAsync(x => x is AiChatEventDto told && told.Type == type);

            lock (_app.Broadcasts.Sent)
                return _app.Broadcasts.Sent.Select(x => x.Payload).OfType<AiChatEventDto>().ToList();
        }

        private string LastSent()
        {
            return _app.Web.Requests.Last(x => x.Contains("/api/chat", StringComparison.Ordinal));
        }

        [Fact]
        public async Task The_model_looks_in_the_flows_and_answers()
        {
            _app.Database.SaveFlow(new Flow { Name = "Claim chest rewards" });
            await _models.StartOllamaAsync("completion", "tools");
            _models.UsesAToolThenSays("SearchFlows", new { text = "chest" }, "One of them does.");

            await _app.DoAsync("Ai.ask", Question("Which flows open a chest?"));
            List<AiChatEventDto> told = await ToldUntilAsync(AiChatEventTypeEnum.DONE);

            told.Select(x => x.Type).Where(x => x != AiChatEventTypeEnum.TEXT).ShouldBe([AiChatEventTypeEnum.STARTED, AiChatEventTypeEnum.TOOL_STARTED, AiChatEventTypeEnum.TOOL_FINISHED, AiChatEventTypeEnum.DONE]);
            told.ShouldAllBe(x => x.AnswerId == "a1");
            told[0].Model.ShouldBe(TestModels.LOCAL);
            told[1].Activity.ShouldBe("Searched your flows for \"chest\"");
            told[^1].Text.ShouldBe("One of them does.");
            LastSent().ShouldContain("Claim chest rewards");
        }

        [Fact]
        public async Task What_was_said_before_and_the_flow_that_is_open_go_along()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim chest rewards" });
            await _models.StartOllamaAsync("completion", "tools");
            _models.Says("Every morning.");
            AiChatRequestDto request = Question("And how often?");
            request.Messages.Insert(0, new AiChatMessageDto { Role = "assistant", Text = "It opens chests." });
            request.FlowId = flowId;

            await _app.DoAsync("Ai.ask", request);
            await ToldUntilAsync(AiChatEventTypeEnum.DONE);

            LastSent().ShouldContain("Claim chest rewards");
            LastSent().ShouldContain("It opens chests.");
            LastSent().ShouldContain("And how often?");
        }

        [Fact]
        public async Task Without_a_model_without_its_answer_or_with_an_empty_one_it_says_so()
        {
            await _app.DoAsync("Ai.ask", Question("Hello?"));
            (await ToldUntilAsync(AiChatEventTypeEnum.FAILED))[^1].Error.ShouldBe("AI is off until Ollama is running on this machine with a model downloaded. Choose the model in Settings.");

            _app.Broadcasts.Sent.Clear();
            await _models.StartOllamaAsync("completion", "tools");
            await _app.DoAsync("Ai.ask", new AiChatRequestDto { AnswerId = "a2", Messages = Question("Hello?").Messages });
            AiChatEventDto unreached = (await ToldUntilAsync(AiChatEventTypeEnum.FAILED))[^1];
            (unreached.Error, unreached.ErrorDetail).ShouldBe(("The model could not be reached.", $"Nothing is at {TestModels.OLLAMA}/api/chat."));

            _app.Broadcasts.Sent.Clear();
            _models.Says(" ");
            await _app.DoAsync("Ai.ask", new AiChatRequestDto { AnswerId = "a3", Messages = Question("Hello?").Messages });
            (await ToldUntilAsync(AiChatEventTypeEnum.FAILED))[^1].Error.ShouldBe("The model finished without writing an answer.");
        }

        [Fact]
        public async Task One_still_being_written_is_not_started_twice_and_can_be_stopped()
        {
            await _models.StartOllamaAsync("completion", "tools");
            _app.Web.Answers($"{TestModels.OLLAMA}/api/chat", _ => new TaskCompletionSource<string>().Task);
            await _app.DoAsync("Ai.ask", Question("Hello?"));
            await ToldUntilAsync(AiChatEventTypeEnum.STARTED);

            (await _app.RefusedAsync("Ai.ask", Question("Hello?"))).ShouldBe("This answer has already started.");
            await _app.DoAsync("Ai.stopAnswer", "a1");

            (await ToldUntilAsync(AiChatEventTypeEnum.STOPPED)).Select(x => x.Type).ShouldBe([AiChatEventTypeEnum.STARTED, AiChatEventTypeEnum.STOPPED]);
        }

        // Stop pressed as the answer ended.
        [Fact]
        public async Task Stopping_one_that_has_ended_changes_nothing()
        {
            await _app.DoAsync("Ai.stopAnswer", "a1");

            _app.Broadcasts.Sent.ShouldBeEmpty();
        }
    }
}
