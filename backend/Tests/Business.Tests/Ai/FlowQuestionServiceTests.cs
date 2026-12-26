using System.Net;
using System.Text.Json;
using Business.Ai;
using Business.Ai.Tools;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Tests.Shared;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai
{
    /// <summary>An answer as it comes: what it looked at in plain words, then only the words that answer.</summary>
    public sealed class FlowQuestionServiceTests : IAsyncDisposable
    {
        private const string ANSWER_ID = "answer-1";
        private const string MODEL = TestServices.LOCAL_MODEL;

        // Longer than the app holds words back to show several at once.
        private static readonly TimeSpan A_MOMENT = TimeSpan.FromMilliseconds(60);

        private readonly TestServices _services = new TestServices();
        private readonly List<AiChatEventDto> _events = new List<AiChatEventDto>();
        private readonly IFlowQuestionService _questions;

        public FlowQuestionServiceTests()
        {
            _services.ChooseLocalModel("completion", "tools", "vision");
            _questions = _services.Service<IFlowQuestionService>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private static AiChatRequestDto Question()
        {
            return new AiChatRequestDto { AnswerId = ANSWER_ID, Messages = [new AiChatMessageDto { Role = "user", Text = "Why did it fail?" }] };
        }

        private Task AskAsync(AiChatRequestDto? request = null, CancellationToken? ct = null)
        {
            return _questions.AskAsync(request ?? Question(), Add, ct ?? Ct);
        }

        // Some tests read them while more come.
        private void Add(AiChatEventDto chatEvent)
        {
            lock (_events)
                _events.Add(chatEvent);
        }

        private List<AiChatEventDto> EventsOf(AiChatEventTypeEnum type)
        {
            lock (_events)
                return _events.Where(x => x.Type == type).ToList();
        }

        private string Answer()
        {
            return EventsOf(AiChatEventTypeEnum.DONE).ShouldHaveSingleItem().Text;
        }

        // One failed step, whose screenshot was kept.
        private Execution SaveExecution(bool isDeleted = false)
        {
            FlowStep step = new FlowStep { Name = "Check number", FlowStepType = FlowStepTypeEnum.WAIT };
            int flowId = _services.Database.SaveFlow(new Flow { Name = "Price - Crude Oil" }, step);

            Execution execution = new Execution { FlowId = flowId, Status = ExecutionStatusEnum.FAILED, ScreenshotFolderName = "Price 1", IsDeleted = isDeleted };
            _services.Database.SaveExecution(execution, new ExecutionStep { Name = "Check number", FlowStepId = step.Id, FlowStepType = FlowStepTypeEnum.WAIT, Outcome = StepOutcomeEnum.FAILURE, ScreenshotFileName = "1.jpg" });

            string screenshot = _services.Paths.GetExecutionScreenshotPath("Price 1", "1.jpg").ShouldNotBeNull();
            Directory.CreateDirectory(Path.GetDirectoryName(screenshot)!);
            File.WriteAllBytes(screenshot, [42]);

            return execution;
        }

        // ================================================================
        // Whether it can be asked
        // ================================================================

        [Fact]
        public async Task A_local_model_that_calls_tools_can_be_asked()
        {
            AiChatAvailabilityDto availability = await _questions.GetAvailabilityAsync(Ct);

            (availability.IsAvailable, availability.Model, availability.IsCloud, availability.CanSendScreenData, availability.Reason).ShouldBe((true, MODEL, false, true, ""));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_cloud_model_is_said_to_be_one_and_whether_it_may_see_the_screen(bool canSeeTheScreen)
        {
            _services.ChooseCloudModel(canSeeTheScreen);

            AiChatAvailabilityDto availability = await _questions.GetAvailabilityAsync(Ct);

            (availability.IsAvailable, availability.Model, availability.IsCloud, availability.CanSendScreenData).ShouldBe((true, TestServices.CLOUD_MODEL, true, canSeeTheScreen));
        }

        [Fact]
        public async Task A_model_that_calls_no_tools_cannot_be_asked()
        {
            _services.ChooseLocalModel("completion", "vision");

            AiChatAvailabilityDto availability = await _questions.GetAvailabilityAsync(Ct);

            (availability.IsAvailable, availability.Model).ShouldBe((false, MODEL));
            availability.Reason.ShouldBe($"{MODEL} cannot call tools, so it cannot read your flows to answer. Choose one that can under Settings, AI, such as qwen3.5:4b.");
        }

        [Fact]
        public async Task Nothing_is_asked_while_AI_is_off()
        {
            _services.Ollama.IsRunning = false;

            await AskAsync();

            AiChatEventDto failed = _events.ShouldHaveSingleItem();
            (failed.AnswerId, failed.Type).ShouldBe((ANSWER_ID, AiChatEventTypeEnum.FAILED));
            failed.Error.ShouldBe("AI is off until Ollama is running on this machine with a model downloaded. Choose the model in Settings.");
        }

        [Fact]
        public async Task Ollama_stopped_right_after_it_was_checked_is_said_the_same()
        {
            _services.Web.Answers($"{FakeOllama.ADDRESS}/api/show", _ =>
            {
                _services.Ollama.IsRunning = false;
                return Task.FromResult("""{"capabilities":["tools"]}""");
            });

            await AskAsync();

            _events.ShouldHaveSingleItem().Error.ShouldStartWith("AI is off until Ollama is running");
            _services.Ollama.Chats.ShouldBeEmpty();
        }

        // ================================================================
        // What the model is given
        // ================================================================

        [Fact]
        public async Task The_model_is_given_the_whole_conversation_and_every_tool()
        {
            AiChatRequestDto request = Question();
            request.Messages.Add(new AiChatMessageDto { Role = "Assistant", Text = "The check read nothing." });
            request.Messages.Add(new AiChatMessageDto { Role = "user", Text = "Since when?" });

            await AskAsync(request);

            OllamaChat chat = _services.Ollama.Chats.ShouldHaveSingleItem();
            chat.Model.ShouldBe(MODEL);
            chat.Instructions.ShouldStartWith("You answer questions about this GUI automation app");
            chat.Messages.Select(x => (x.Role, x.Text)).ShouldBe([("user", "Why did it fail?"), ("assistant", "The check read nothing."), ("user", "Since when?")]);
            chat.Tools.Count.ShouldBe(13);
            chat.Request.GetProperty("options").GetProperty("num_predict").GetInt32().ShouldBe(4000);
        }

        // ================================================================
        // The answer
        // ================================================================

        [Fact]
        public async Task An_answer_is_started_written_and_ended()
        {
            _services.Ollama.Says("The check ", "read nothing.");

            await AskAsync();

            _events.ShouldAllBe(x => x.AnswerId == ANSWER_ID);
            (_events[0].Type, _events[0].Model).ShouldBe((AiChatEventTypeEnum.STARTED, MODEL));
            _events[^1].Type.ShouldBe(AiChatEventTypeEnum.DONE);
            Answer().ShouldBe("The check read nothing.");
        }

        [Fact]
        public async Task It_is_shown_while_it_is_being_written()
        {
            OllamaStream writing = _services.Ollama.StartsWriting();
            Task asking = AskAsync();

            int words = 0;
            while (EventsOf(AiChatEventTypeEnum.TEXT).Count < 3)
            {
                words++;
                await writing.WriteTextAsync($"{words} ");
                await Task.Delay(10, Ct);
            }

            EventsOf(AiChatEventTypeEnum.DONE).ShouldBeEmpty();
            writing.End();
            await asking;

            // Those still held back at the end are in the whole answer.
            Answer().ShouldBe(string.Join(' ', Enumerable.Range(1, words)));
            Answer().ShouldStartWith(string.Concat(EventsOf(AiChatEventTypeEnum.TEXT).Select(x => x.Text)).Trim());
        }

        // Every window gets each of these messages.
        [Fact]
        public async Task Words_that_come_fast_are_shown_many_at_a_time()
        {
            OllamaStream writing = _services.Ollama.StartsWriting();
            Task asking = AskAsync();
            await writing.AskedAsync();
            await Task.Delay(A_MOMENT, Ct);

            for (int i = 1; i <= 500; i++)
                await writing.WriteTextAsync($"{i} ");

            writing.End();
            await asking;

            EventsOf(AiChatEventTypeEnum.TEXT).Count.ShouldBeInRange(1, 100);
            Answer().ShouldBe(string.Join(' ', Enumerable.Range(1, 500)));
        }

        // Ollama ends every answer with a line that has no words in it.
        [Fact]
        public async Task A_line_without_words_shows_nothing()
        {
            OllamaStream writing = _services.Ollama.StartsWriting();
            Task asking = AskAsync();
            await writing.AskedAsync();
            await Task.Delay(A_MOMENT, Ct);
            await writing.WriteTextAsync("It failed.");
            await Task.Delay(A_MOMENT, Ct);
            await writing.WriteLineAsync(new { message = new { role = "assistant", content = "" }, done = true });
            writing.End();
            await asking;

            EventsOf(AiChatEventTypeEnum.TEXT).ShouldHaveSingleItem().Text.ShouldBe("It failed.");
        }

        [Fact]
        public async Task What_it_wrote_on_the_way_to_a_tool_is_not_the_answer()
        {
            _services.Ollama.UsesTool(nameof(DbQueryTools.GetExecutions), new { flowId = 0 }, "Let me check the executions. ");
            _services.Ollama.Says("It failed.");

            await AskAsync();

            Answer().ShouldBe("It failed.");
        }

        [Fact]
        public async Task Nor_is_what_was_held_back_of_it_shown_with_the_answer()
        {
            _services.Ollama.UsesTool(nameof(DbQueryTools.GetExecutions), new { flowId = 0 }, "Let ", "me ", "check ", "the ", "executions. ");
            OllamaStream writing = _services.Ollama.StartsWriting();
            Task asking = AskAsync();
            await writing.AskedAsync();
            await Task.Delay(A_MOMENT, Ct);
            await writing.WriteTextAsync("It failed.");
            writing.End();
            await asking;

            int found = _events.FindIndex(x => x.Type == AiChatEventTypeEnum.TOOL_FINISHED);
            _events.Skip(found).Where(x => x.Type == AiChatEventTypeEnum.TEXT).Select(x => x.Text).ShouldBe(["It failed."]);
        }

        [Fact]
        public async Task A_model_that_writes_nothing_is_a_failure_rather_than_an_empty_answer()
        {
            _services.Ollama.Says("  ");

            await AskAsync();

            EventsOf(AiChatEventTypeEnum.DONE).ShouldBeEmpty();
            _events[^1].Error.ShouldBe("The model finished without writing an answer.");
        }

        [Fact]
        public async Task A_stopped_answer_is_never_reported_as_done()
        {
            using CancellationTokenSource stop = new CancellationTokenSource();
            OllamaStream writing = _services.Ollama.StartsWriting();
            Task asking = AskAsync(ct: stop.Token);
            await writing.WriteTextAsync("Half ");

            await stop.CancelAsync();
            await writing.WriteTextAsync("of it.");

            await Should.ThrowAsync<OperationCanceledException>(asking);
            EventsOf(AiChatEventTypeEnum.DONE).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_question_Ollama_refuses_is_passed_on_with_what_it_said()
        {
            _services.Ollama.Refuses(HttpStatusCode.BadRequest, "invalid image input");

            Exception refused = await Should.ThrowAsync<Exception>(() => AskAsync());

            refused.Message.ShouldBe("invalid image input");
            EventsOf(AiChatEventTypeEnum.DONE).ShouldBeEmpty();
        }

        // ================================================================
        // What it looked at
        // ================================================================

        [Fact]
        public async Task A_tool_is_said_in_plain_words_with_the_flow_by_name()
        {
            int flowId = SaveExecution().FlowId;
            _services.Ollama.UsesTool(nameof(DbQueryTools.GetExecutions), new { flowId });

            await AskAsync();

            AiChatEventDto started = EventsOf(AiChatEventTypeEnum.TOOL_STARTED).ShouldHaveSingleItem();
            started.Activity.ShouldBe("Listed the executions of Price - Crude Oil");
            EventsOf(AiChatEventTypeEnum.TOOL_FINISHED).ShouldHaveSingleItem().ActivityId.ShouldBe(started.ActivityId);

            // Asked again with what the tool gave.
            OllamaMessage given = _services.Ollama.Chats[1].Messages[^1];
            given.Role.ShouldBe("tool");
            given.Text.ShouldContain("\"leftOut\":0,\"rows\":[{", Case.Sensitive);
            given.Text.ShouldContain("Price - Crude Oil");
        }

        // A model that used several has to know which one each result is from.
        [Fact]
        public async Task What_a_tool_gave_goes_back_under_the_call_it_answers()
        {
            _services.Ollama.UsesTool(nameof(DbQueryTools.CountStepsByType), new { flowId = 1 });
            _services.Ollama.UsesTool(nameof(DbQueryTools.GetDiscordBots), new { });

            await AskAsync();

            _services.Ollama.Chats[^1].Messages.Where(x => x.Role == "tool").Select(x => (x.ToolCallId, x.ToolName))
                .ShouldBe([("call_1", nameof(DbQueryTools.CountStepsByType)), ("call_2", nameof(DbQueryTools.GetDiscordBots))]);
        }

        [Fact]
        public async Task A_step_read_from_an_execution_can_be_opened_under_the_name_it_executed_with()
        {
            Execution execution = SaveExecution();
            using (AppDbContext db = _services.Database.CreateDbContext())
            {
                db.FlowSteps.Single().Name = "Check number exists";
                db.SaveChanges();
            }

            _services.Ollama.UsesTool(nameof(DbQueryTools.GetExecutionSteps), new { executionId = execution.Id });

            await AskAsync();

            AiChatStepReferenceDto step = EventsOf(AiChatEventTypeEnum.TOOL_FINISHED).ShouldHaveSingleItem().Steps.ShouldHaveSingleItem();
            (step.FlowId, step.FlowStepId, step.Name).ShouldBe((execution.FlowId, execution.ExecutionSteps.Single().FlowStepId!.Value, "Check number"));
        }

        [Fact]
        public async Task A_step_deleted_since_has_nothing_to_open()
        {
            Execution execution = SaveExecution();
            using (AppDbContext db = _services.Database.CreateDbContext())
            {
                db.FlowSteps.Remove(db.FlowSteps.Single());
                db.SaveChanges();
            }

            _services.Ollama.UsesTool(nameof(DbQueryTools.GetExecutionSteps), new { executionId = execution.Id });

            await AskAsync();

            EventsOf(AiChatEventTypeEnum.TOOL_FINISHED).ShouldHaveSingleItem().Steps.ShouldBeEmpty();
        }

        [Fact]
        public async Task The_user_guide_is_looked_into_as_the_flows_are()
        {
            TestModelFiles.WriteTextEmbedder(_services.Paths, "loop");
            _services.Ollama.UsesTool(nameof(AiDocumentTools.SearchAiDocuments), new { question = "What does a loop do?" });

            await AskAsync();

            EventsOf(AiChatEventTypeEnum.TOOL_STARTED).ShouldHaveSingleItem().Activity.ShouldBe("Searched the user guide");
            _services.Ollama.Chats[1].Messages[^1].Text.ShouldContain("loop");
        }

        // A small model gets a name or an argument wrong now and then.
        [Theory]
        [InlineData("GetEverything", "{}", "Looked something up")]
        [InlineData(nameof(DbQueryTools.GetFlow), """{"flowId":"the oil one"}""", "Read ")]
        public async Task A_tool_called_wrongly_is_told_so_and_the_answer_goes_on(string tool, string arguments, string activity)
        {
            _services.Ollama.UsesTool(tool, JsonSerializer.Deserialize<JsonElement>(arguments));
            _services.Ollama.Says("I could not find it.");

            await AskAsync();

            EventsOf(AiChatEventTypeEnum.TOOL_STARTED).ShouldHaveSingleItem().Activity.ShouldBe(activity);
            _services.Ollama.Chats[1].Messages[^1].Text.ShouldContain("Error: ");
            Answer().ShouldBe("I could not find it.");
        }

        [Fact]
        public async Task A_model_that_never_stops_looking_things_up_is_stopped()
        {
            for (int i = 0; i < 20; i++)
                _services.Ollama.UsesTool(nameof(DbQueryTools.GetSettings), new { });

            await AskAsync();

            _services.Ollama.Chats.Count.ShouldBe(9);
            _events[^1].Error.ShouldBe("The model finished without writing an answer.");
        }

        // ================================================================
        // The page it is asked on
        // ================================================================

        [Fact]
        public async Task A_question_from_no_page_says_nothing_about_a_page()
        {
            await AskAsync();

            _services.Ollama.Chats.ShouldHaveSingleItem().Instructions.ShouldNotContain("The user is looking at");
        }

        [Fact]
        public async Task The_model_is_told_which_flow_the_person_is_looking_at()
        {
            AiChatRequestDto request = Question();
            request.FlowId = SaveExecution().FlowId;

            await AskAsync(request);

            _services.Ollama.Chats.ShouldHaveSingleItem().Instructions.ShouldContain($"The user is looking at the flow \"Price - Crude Oil\" (flow id {request.FlowId})");
        }

        [Fact]
        public async Task The_model_is_told_which_execution_and_step_the_person_is_looking_at()
        {
            AiChatRequestDto request = Question();
            request.ExecutionId = SaveExecution().Id;
            request.FlowStepId = 12;

            await AskAsync(request);

            string instructions = _services.Ollama.Chats.ShouldHaveSingleItem().Instructions;
            instructions.ShouldContain($"execution {request.ExecutionId} of the flow \"Price - Crude Oil\"");
            instructions.ShouldContain("The question is about step 12");
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_page_whose_execution_or_flow_is_gone_is_not_mentioned(bool isExecution)
        {
            AiChatRequestDto request = Question();
            if (isExecution)
                request.ExecutionId = SaveExecution(isDeleted: true).Id;
            else
                request.FlowId = 999;

            await AskAsync(request);

            _services.Ollama.Chats.ShouldHaveSingleItem().Instructions.ShouldNotContain("The user is looking at");
        }

        // ================================================================
        // The execution's screenshots
        // ================================================================

        [Fact]
        public async Task Screenshots_go_with_the_newest_question_when_asked_for()
        {
            AiChatRequestDto request = Question();
            request.ExecutionId = SaveExecution().Id;
            request.SendScreenshots = true;
            request.Messages.Add(new AiChatMessageDto { Role = "assistant", Text = "It read nothing." });
            request.Messages.Add(new AiChatMessageDto { Role = "user", Text = "Look at the screen." });

            await AskAsync(request);

            _events[0].Images.ShouldBe(["Screen at \"Check number\""]);

            // Each after a label that says what it is.
            IReadOnlyList<OllamaMessage> messages = _services.Ollama.Chats.ShouldHaveSingleItem().Messages;
            messages.SelectMany(x => x.Images).ShouldHaveSingleItem().ShouldBe([42]);
            messages[^1].Images.ShouldHaveSingleItem();
            string.Concat(messages.Select(x => x.Text)).ShouldContain("The screen AT the step that failed, \"Check number\".");
        }

        [Theory]
        [InlineData(false, true, "user")]
        [InlineData(true, false, "user")]
        [InlineData(true, true, "assistant")]
        public async Task Screenshots_stay_here_when_not_asked_for_or_with_nothing_to_go_with(bool isAsked, bool isExecution, string role)
        {
            int executionId = SaveExecution().Id;
            AiChatRequestDto request = Question();
            request.Messages[0].Role = role;
            request.SendScreenshots = isAsked;
            if (isExecution)
                request.ExecutionId = executionId;

            await AskAsync(request);

            _events[0].Images.ShouldBeEmpty();
            _services.Ollama.Chats.ShouldHaveSingleItem().Messages.ShouldAllBe(x => x.Images.Count == 0);
        }

        [Fact]
        public async Task An_execution_that_kept_none_is_asked_about_without()
        {
            Execution execution = SaveExecution();
            File.Delete(_services.Paths.GetExecutionScreenshotPath("Price 1", "1.jpg")!);
            AiChatRequestDto request = Question();
            request.ExecutionId = execution.Id;
            request.SendScreenshots = true;

            await AskAsync(request);

            _events[0].Images.ShouldBeEmpty();
            Answer().ShouldBe("Done.");
        }

        [Theory]
        [InlineData(false, 0)]
        [InlineData(true, 1)]
        public async Task A_cloud_model_is_sent_screenshots_only_once_allowed(bool canSeeTheScreen, int sent)
        {
            _services.ChooseCloudModel(canSeeTheScreen);
            AiChatRequestDto request = Question();
            request.ExecutionId = SaveExecution().Id;
            request.SendScreenshots = true;

            await AskAsync(request);

            _events[0].Images.Count.ShouldBe(sent);
            _services.Ollama.Chats.ShouldHaveSingleItem().Messages.SelectMany(x => x.Images).Count().ShouldBe(sent);
        }
    }
}
