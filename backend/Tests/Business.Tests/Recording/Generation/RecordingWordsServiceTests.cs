using System.Net;
using System.Text.Json;
using Business.Ai.Helpers;
using Business.Ai.Providers;
using Business.FlowScript.Models;
using Business.Recording.Draft;
using Business.Recording.Generation;
using Business.Recording.Generation.Models;
using Core.Enums;
using Core.Models.Database;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Recording.Generation
{
    /// <summary>
    /// A model asked for the words of a draft, by a schema that lets it answer for the draft's own
    /// searches alone, and its answer read however it is wrapped.
    /// </summary>
    public sealed class RecordingWordsServiceTests : IAsyncDisposable
    {
        private const string NAMED = """{ "steps": [{ "id": "S1", "name": "Find the email field", "comment": "", "notFound": "" }], "questions": [], "notes": [] }""";

        private readonly TestServices _services = new TestServices();
        private readonly IRecordingWordsService _words;
        private readonly RecordingOutline _outline;
        private readonly List<int> _attempts = [];

        public RecordingWordsServiceTests()
        {
            _services.ChooseLocalModel("completion");
            _words = _services.Service<IRecordingWordsService>();

            FlowScriptSchema flow = new FlowScriptSchema { Flow = new Flow { Name = "Download invoices" } };
            flow.Areas.Add(new FlowArea { Name = "chrome", IsMain = true, Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "chrome", ScalesWith = ScalesWithEnum.DPI });

            InvoicesRecording invoices = new InvoicesRecording(_services);
            RecordingDraft draft = _services.Service<IRecordingDraftBuilder>().Build(flow, invoices.Recorded, invoices.Reviewed, InvoicesRecording.ScreenAt, null, null);
            _outline = RecordingOutline.Of(draft, invoices.Recorded);
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private List<OllamaChat> Asked
        {
            get { return _services.Ollama.Chats; }
        }

        private Task<RecordingWordsResult> NameAsync(bool isReadTextSent = true, CancellationToken? ct = null)
        {
            return _words.NameAsync(_outline, "The request.", isReadTextSent, _attempts.Add, ct ?? Ct);
        }

        private JsonElement AskedFor(string property)
        {
            return Asked.Single().Request.GetProperty("format").GetProperty("properties").GetProperty(property);
        }

        // ================================================================
        // What it asks
        // ================================================================

        [Fact]
        public void The_request_is_the_outline_with_the_example_after_it()
        {
            _words.RequestOf(_outline, "").ShouldBe(_outline.Text);
            _words.RequestOf(_outline, "Names of another flow.").ShouldBe($"{_outline.Text}\n\nNames of another flow.");
        }

        [Fact]
        public async Task The_model_is_given_its_instructions_and_the_request_and_no_freedom()
        {
            _services.Ollama.Says(NAMED);

            RecordingWordsResult result = await NameAsync();

            OllamaChat asked = Asked.ShouldHaveSingleItem();
            asked.Instructions.ShouldBe(AiPromptHelper.NameRecordedSteps);
            asked.Messages.Select(x => (x.Role, x.Text)).ShouldBe([("user", "The request.")]);
            asked.Request.GetProperty("options").GetProperty("temperature").GetDouble().ShouldBe(0);

            result.Request.ShouldBe("The request.");
            result.ErrorMessage.ShouldBeNull();
            result.Words!.Steps!.Single().Name.ShouldBe("Find the email field");
            (result.Attempts, _attempts.Single()).ShouldBe((1, 1));
        }

        [Fact]
        public async Task Names_may_only_be_given_to_the_draft_s_own_searches()
        {
            _services.Ollama.Says(NAMED);

            await NameAsync();

            JsonElement step = AskedFor("steps").GetProperty("items");
            Texts(step.GetProperty("properties").GetProperty("id").GetProperty("enum")).ShouldBe(["S1"]);
            Texts(step.GetProperty("required")).ShouldBe(["id", "name", "comment", "notFound"]);
            step.GetProperty("additionalProperties").GetBoolean().ShouldBeFalse();
            AskedFor("questions").GetProperty("maxItems").GetInt32().ShouldBe(3);
            AskedFor("notes").GetProperty("maxItems").GetInt32().ShouldBe(3);
        }

        [Fact]
        public async Task Without_what_was_read_off_the_screen_it_is_told_the_names_are_placeholders()
        {
            _services.Ollama.Says(NAMED);

            await NameAsync(isReadTextSent: false);

            Asked.Single().Instructions.ShouldBe($"{AiPromptHelper.NameRecordedSteps}\n\n{AiPromptHelper.NamesArePlaceholders}");
        }

        // Without what was read there are no words to check for.
        [Theory]
        [InlineData(true, 3)]
        [InlineData(false, 0)]
        public async Task A_test_is_asked_for_at_most_four_stages_and_three_checks(bool isReadTextSent, int checks)
        {
            _services.Ollama.Says("""{ "stages": [{ "before": "S1", "name": "Sign in", "comment": "" }], "checks": [], "questions": [], "notes": [] }""");

            RecordingWordsResult result = await _words.ProposeTestAsync(_outline, isReadTextSent, _attempts.Add, Ct);

            result.Words!.Stages!.Single().Name.ShouldBe("Sign in");
            result.Request.ShouldBe(_outline.Text);

            OllamaChat asked = Asked.Single();
            asked.Instructions.ShouldBe(AiPromptHelper.ProposeTestParts);
            asked.Messages.Single().Text.ShouldBe(_outline.Text);
            AskedFor("stages").GetProperty("maxItems").GetInt32().ShouldBe(4);
            AskedFor("checks").GetProperty("maxItems").GetInt32().ShouldBe(checks);
            Texts(AskedFor("stages").GetProperty("items").GetProperty("properties").GetProperty("before").GetProperty("enum")).ShouldBe(["S1"]);
            Texts(AskedFor("checks").GetProperty("items").GetProperty("properties").GetProperty("after").GetProperty("enum")).ShouldBe(["S1"]);
            Texts(AskedFor("checks").GetProperty("items").GetProperty("required")).ShouldBe(["after", "words", "name", "comment", "notFound"]);
        }

        // ================================================================
        // What it reads
        // ================================================================

        [Theory]
        [InlineData("```json\n{0}\n```")]
        [InlineData("Here are the names you asked for: {0} Let me know if they will do.")]
        [InlineData("\n\n{0}\n")]
        public async Task An_answer_in_a_fence_or_a_sentence_is_read(string wrapped)
        {
            _services.Ollama.Says(wrapped.Replace("{0}", NAMED));

            (await NameAsync()).Words!.Steps!.Single().Id.ShouldBe("S1");
        }

        [Fact]
        public async Task An_answer_may_leave_any_part_out_and_write_its_names_in_capitals()
        {
            _services.Ollama.Says("""{ "STEPS": [{ "ID": "S1", "Name": null }] }""");

            RecordingWords words = (await NameAsync()).Words!;

            words.Steps!.Single().Id.ShouldBe("S1");
            words.Steps!.Single().Name.ShouldBeNull();
            words.Notes.ShouldBeNull();
            words.Questions.ShouldBeNull();
        }

        [Theory]
        [InlineData("I cannot name these.")]
        [InlineData("{ the names }")]
        [InlineData("} and {")]
        [InlineData("""{ "steps": "S1" }""")]
        [InlineData("")]
        public async Task An_answer_that_does_not_read_is_asked_for_once_more(string answer)
        {
            Queue<string> answers = new Queue<string>([answer, NAMED]);
            _services.Ollama.Says(_ => answers.Dequeue());

            RecordingWordsResult result = await NameAsync();

            result.Words.ShouldNotBeNull();
            result.Attempts.ShouldBe(2);
            _attempts.ShouldBe([1, 2]);
        }

        [Fact]
        public async Task Two_answers_that_do_not_read_are_the_end_of_it()
        {
            _services.Ollama.Says("I cannot name these.");

            RecordingWordsResult result = await NameAsync();

            result.Words.ShouldBeNull();
            result.ErrorMessage.ShouldBe("No answer from the model read as the JSON asked for in 2 attempts.");
            result.Attempts.ShouldBe(2);
            Asked.Count.ShouldBe(2);
        }

        // ================================================================
        // When it cannot be asked
        // ================================================================

        [Fact]
        public async Task With_no_model_chosen_it_says_to_choose_one()
        {
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, "");

            RecordingWordsResult result = await NameAsync();

            result.ErrorMessage.ShouldBe(AiProviderService.NOT_SET_UP);
            result.Request.ShouldBe("The request.");
            result.Attempts.ShouldBe(0);
            _attempts.ShouldBeEmpty();
            Asked.ShouldBeEmpty();
        }

        // Asking again would be refused again.
        [Fact]
        public async Task A_model_that_refuses_is_not_asked_again_and_its_reason_is_said()
        {
            _services.Ollama.Refuses(HttpStatusCode.BadRequest, "the request is too long");

            RecordingWordsResult result = await NameAsync();

            result.Words.ShouldBeNull();
            result.ErrorMessage.ShouldBe("The model could not be reached. the request is too long");
            Asked.ShouldHaveSingleItem();
            _services.Log.Entries.ShouldBe(["Warning: The model could not write the words of the draft. the request is too long"]);
        }

        [Fact]
        public async Task Giving_up_is_passed_on()
        {
            OllamaStream answer = _services.Ollama.StartsWriting();
            using CancellationTokenSource giveUp = CancellationTokenSource.CreateLinkedTokenSource(Ct);

            Task<RecordingWordsResult> asking = NameAsync(ct: giveUp.Token);
            await answer.AskedAsync();
            await giveUp.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(asking);
            _services.Log.Entries.ShouldBeEmpty();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static List<string?> Texts(JsonElement array)
        {
            return array.EnumerateArray().Select(x => x.GetString()).ToList();
        }
    }
}
