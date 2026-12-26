using System.Net;
using System.Text.Json;
using Business.Ai.Helpers;
using Business.Ai.Providers;
using Business.Ai.ScriptRevision;
using Business.Ai.ScriptRevision.Models;
using Business.FlowScript.Diagnostics;
using Business.FlowScript.Export;
using Business.FlowScript.Models;
using Business.Tests.FlowScript;
using Core.Enums;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai.ScriptRevision
{
    /// <summary>
    /// A model revising a script: each answer is the script it was sent, changed as the test says.
    /// The script is the sample flow, which has an input with a value and a secret one.
    /// </summary>
    public sealed class ScriptRevisionServiceTests : IAsyncDisposable
    {
        private const string INSTRUCTION = "Name the steps after what they do.";
        private const string INPUT_VALUE = "jane@example.com";

        private readonly TestServices _services = new TestServices();
        private readonly string _script;

        public ScriptRevisionServiceTests()
        {
            _services.ChooseLocalModel("completion");

            FlowScriptSchema flow = SampleFlow.Build();
            flow.Inputs[0].DefaultValue = INPUT_VALUE;
            _script = Printer.Write(flow);
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private List<OllamaChat> Chats
        {
            get { return _services.Ollama.Chats; }
        }

        private Task<ScriptRevisionResult> ReviseAsync(string? script = null)
        {
            return _services.Service<IScriptRevisionService>().ReviseAsync(script ?? _script, INSTRUCTION, null, null, Ct);
        }

        // The model answers with the script it was sent, changed like this.
        private void ModelAnswers(Func<string, string> change, params (string From, string To)[] renames)
        {
            _services.Ollama.Says(x => Answer(change(Sent(x)), [], renames));
        }

        private int LineOf(string text)
        {
            return _script[.._script.IndexOf(text, StringComparison.Ordinal)].Count(x => x == '\n') + 1;
        }

        private static string Sent(OllamaChat chat)
        {
            string request = chat.Messages[0].Text;
            return request[(request.IndexOf("The script:", StringComparison.Ordinal) + "The script:".Length)..].Trim();
        }

        private static string Answer(string script, string[] notes, params (string From, string To)[] renames)
        {
            return JsonSerializer.Serialize(new { script, notes, inputRenames = renames.Select(x => new { from = x.From, to = x.To }) });
        }

        private static void ShouldBeRefused(ScriptRevisionResult result, DiagnosticCodeEnum code, params string[] messages)
        {
            result.IsRevised.ShouldBeFalse();
            result.Refused.ShouldAllBe(x => x.Code == code);
            result.Refused.Select(x => x.Message).ShouldBe(messages);
        }

        // ================================================================
        // What the model is asked
        // ================================================================

        [Fact]
        public async Task The_model_is_asked_with_the_instruction_the_script_and_how_flows_are_written()
        {
            ModelAnswers(x => x);

            ScriptRevisionResult result = await ReviseAsync();

            OllamaChat chat = Chats.ShouldHaveSingleItem();
            chat.Messages.ShouldHaveSingleItem().Text.ShouldBe(result.Request);
            result.Request.ShouldStartWith($"{INSTRUCTION}\n\nThe script:\n\nScript Language: v1");
            result.Request.ShouldBe(_services.Service<IScriptRevisionService>().RequestOf(_script, INSTRUCTION));

            chat.Instructions.ShouldStartWith(AiPromptHelper.ReviseScript);
            chat.Instructions.ShouldContain("# Flow format");

            // Any model that can answer in JSON will do.
            chat.Tools.ShouldBeEmpty();
            chat.Request.GetProperty("format").GetProperty("properties").EnumerateObject().Select(x => x.Name).ShouldBe(["script", "notes", "inputRenames"]);
        }

        // An input's value is not the model's to see, and so not its to change.
        [Fact]
        public async Task An_input_s_value_is_never_sent_and_is_put_back()
        {
            ModelAnswers(x => x);

            ScriptRevisionResult result = await ReviseAsync();

            Chats[0].Request.GetRawText().ShouldNotContain(INPUT_VALUE);
            result.Request.ShouldNotContain(INPUT_VALUE);
            result.Script.ShouldNotBeNull().ShouldContain($"<[ username ]>      default <[ {INPUT_VALUE} ]>");
        }

        // ================================================================
        // Taken
        // ================================================================

        [Fact]
        public async Task A_clean_answer_is_taken_with_its_notes()
        {
            _services.Ollama.Says(x => Answer(Sent(x).Replace("Find username field", "Find the sign-in field"), [" Check the sign-in field is the first one. ", " "]));

            ScriptRevisionResult result = await ReviseAsync();

            result.IsRevised.ShouldBeTrue();
            result.Script.ShouldBe(_script.Replace("Find username field", "Find the sign-in field"));
            result.Notes.ShouldBe(["Check the sign-in field is the first one."]);
            result.Attempts.ShouldBe(1);
            result.Refused.ShouldBeEmpty();
        }

        [Fact]
        public async Task An_input_renamed_through_the_map_keeps_its_value()
        {
            ModelAnswers(x => x.Replace("username", "user_name"), (" username ", " user_name "));

            ScriptRevisionResult result = await ReviseAsync();

            result.Script.ShouldNotBeNull().ShouldContain($"<[ user_name ]>     default <[ {INPUT_VALUE} ]>");
            result.InputRenames.ShouldBe(new Dictionary<string, string> { ["username"] = "user_name" });
        }

        // A model fills in the map even when it has renamed nothing.
        [Fact]
        public async Task A_rename_that_says_nothing_is_passed_over()
        {
            ModelAnswers(x => x, ("username", "username"), ("", "user_name"), ("password", " "));

            ScriptRevisionResult result = await ReviseAsync();

            result.IsRevised.ShouldBeTrue();
            result.InputRenames.ShouldBeEmpty();
        }

        // What the code owns, whatever the answer makes of it: the author's own words, what each
        // template says of its picture, what is secret, and what kind of flow it is. The import
        // writes the last from the script, so an answer could turn an automation into a QA test.
        [Theory]
        [InlineData("Logs in to Swag Labs", "Does something else")]
        [InlineData("click 60 12   captured 1920x1080 at 120dpi", "click 0 0   at 96dpi")]
        [InlineData("<[ password ]>      secret", "<[ password ]>      default <[ hunter2 ]>")]
        [InlineData("Kind:    automation", "Kind:    qa test")]
        [InlineData("Kind:    automation", "Kind:    automation sub-flow")]
        public async Task What_is_not_the_model_s_to_change_is_put_back(string from, string to)
        {
            ModelAnswers(x => x.Replace(from, to));

            ScriptRevisionResult result = await ReviseAsync();

            Sent(Chats[0]).ShouldContain(from);
            result.Script.ShouldBe(_script);
        }

        // ================================================================
        // Refused
        // ================================================================

        [Fact]
        public async Task A_refused_answer_goes_back_with_its_lines_and_the_next_one_is_taken()
        {
            List<(int Attempt, int Refused)> attempts = [];
            _services.Ollama.Says(x => Answer(x.Messages.Count == 1 ? Sent(x).Replace("Find Image", "Fnid Image") : Sent(x), []));

            ScriptRevisionResult result = await _services.Service<IScriptRevisionService>().ReviseAsync(_script, INSTRUCTION, null, (attempt, refused) => attempts.Add((attempt, refused.Count)), Ct);

            result.IsRevised.ShouldBeTrue();
            result.Attempts.ShouldBe(2);
            attempts.Select(x => x.Attempt).ShouldBe([1, 2]);
            attempts[0].Refused.ShouldBe(0);
            attempts[1].Refused.ShouldBeGreaterThan(0);

            // With what it answered, so it sees what was wrong beside it.
            Chats[1].Messages.Select(x => x.Role).ShouldBe(["user", "assistant", "user"]);
            Chats[1].Messages[1].Text.ShouldContain("Fnid Image");
            Chats[1].Messages[2].Text.ShouldStartWith("That answer was refused, and nothing was saved.");
            Chats[1].Messages[2].Text.ShouldContain($"\n- line {LineOf("Find Image")}, column 1, TOKEN_UNEXPECTED: ");
        }

        [Fact]
        public async Task An_answer_refused_three_times_is_given_up()
        {
            ModelAnswers(x => x.Replace("template-u9d3n.png", "template-zzzzz.png"));

            ScriptRevisionResult result = await ReviseAsync();

            ShouldBeRefused(result, DiagnosticCodeEnum.TEMPLATE_NOT_CUT, "<[ template-zzzzz.png ]> is not a template the script named. Name only these: template-u9d3n.png, template-w2h6r.png.");
            result.Attempts.ShouldBe(ScriptRevisionService.ATTEMPT_COUNT);
            Chats.Count.ShouldBe(ScriptRevisionService.ATTEMPT_COUNT);
        }

        // A bot is a webhook on this machine, so one the model makes up is a bot nobody has.
        [Fact]
        public async Task A_discord_bot_the_script_did_not_name_is_refused()
        {
            ModelAnswers(x => x.Replace("<[ Alerts ]>", "<[ Night shift ]>"));

            ShouldBeRefused(await ReviseAsync(), DiagnosticCodeEnum.DISCORD_BOT_NOT_GIVEN, "<[ Night shift ]> is not a Discord bot the script named. Send only through these: Alerts.");
        }

        [Fact]
        public async Task Where_the_script_names_no_discord_bot_any_is_refused()
        {
            FlowScriptSchema flow = SampleFlow.Build();
            flow.DiscordBots.Clear();
            _services.Ollama.Says(Answer(_script, []));

            ScriptRevisionResult result = await ReviseAsync(Printer.Write(flow));

            ShouldBeRefused(result, DiagnosticCodeEnum.DISCORD_BOT_NOT_GIVEN, "<[ Alerts ]> is not a Discord bot the script named. The script names none, so a Notify you add has no through.");
        }

        [Theory]
        [InlineData("Id:      8f14e45f", "Id:      00000000")]
        [InlineData("Flow:    Login and add to cart", "Flow:    Sign in")]
        public async Task The_flow_s_name_and_id_cannot_change(string from, string to)
        {
            ModelAnswers(x => x.Replace(from, to));

            ShouldBeRefused(await ReviseAsync(), DiagnosticCodeEnum.FLOW_CHANGED, "Keep the Flow: and Id: lines as they were: Login and add to cart, 8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111.");
        }

        [Fact]
        public async Task An_input_renamed_without_the_map_is_refused()
        {
            ModelAnswers(x => x.Replace("username", "user_name"));

            ShouldBeRefused(await ReviseAsync(), DiagnosticCodeEnum.INPUT_NOT_RENAMED,
                "The input username is missing. Keep every input, and rename one only through inputRenames.",
                "The input user_name is not one the script had. Never add an input, and rename one only through inputRenames.");
        }

        [Fact]
        public async Task A_rename_of_an_input_nobody_has_is_refused()
        {
            ModelAnswers(x => x, ("email", "address"));

            ShouldBeRefused(await ReviseAsync(), DiagnosticCodeEnum.INPUT_NOT_RENAMED, "There is no input email to rename.");
        }

        // What one caller requires of an answer - a QA test's stages - goes back as the rest does.
        [Fact]
        public async Task What_the_caller_requires_is_refused_and_sent_back_like_the_rest()
        {
            _services.Ollama.Says(x => Answer(x.Messages.Count == 1 ? Sent(x) : Sent(x).Replace("Find username field", "Find the sign-in field"), []));

            Func<FlowScriptSchema, IReadOnlyList<Diagnostic>> requireSignIn = answer =>
            {
                if (answer.Steps.Any(y => y.Name == "Find the sign-in field"))
                    return [];

                return [Diagnostic.Error(DiagnosticCodeEnum.TEMPLATE_NOT_CUT, 1, 1, "Name the search after the sign-in field.")];
            };

            ScriptRevisionResult result = await _services.Service<IScriptRevisionService>().ReviseAsync(_script, INSTRUCTION, requireSignIn, null, Ct);

            result.IsRevised.ShouldBeTrue();
            result.Attempts.ShouldBe(2);
            Chats[1].Messages[^1].Text.ShouldEndWith("\n- line 1, column 1, TEMPLATE_NOT_CUT: Name the search after the sign-in field.");
        }

        [Fact]
        public async Task An_answer_that_is_not_the_JSON_asked_for_is_refused()
        {
            _services.Ollama.Says("Sure! Here is the revised flow.");

            ShouldBeRefused(await ReviseAsync(), DiagnosticCodeEnum.ANSWER_UNREADABLE, "The answer was not the JSON asked for: { script, notes, inputRenames }.");
        }

        // Nothing in an answer is trusted to be there.
        [Theory]
        [InlineData("{}")]
        [InlineData("""{ "script": null, "notes": null, "inputRenames": null }""")]
        [InlineData("""{ "script": "", "notes": [null], "inputRenames": [{ "from": null, "to": null }] }""")]
        public async Task An_answer_with_nothing_in_it_is_refused(string answer)
        {
            _services.Ollama.Says(answer);

            ScriptRevisionResult result = await ReviseAsync();

            result.IsRevised.ShouldBeFalse();
            result.Refused.ShouldNotBeEmpty();
            result.ErrorMessage.ShouldBeNull();
        }

        // ================================================================
        // No answer at all
        // ================================================================

        [Fact]
        public async Task A_script_that_does_not_read_cleanly_is_not_sent()
        {
            ScriptRevisionResult result = await ReviseAsync(_script.Replace("Find Image", "Fnid Image"));

            result.ErrorMessage.ShouldBe("The script to revise does not read cleanly itself.");
            (result.IsRevised, result.Attempts, result.Request).ShouldBe((false, 0, ""));
            Chats.ShouldBeEmpty();
        }

        [Fact]
        public async Task With_no_model_set_up_nothing_is_asked()
        {
            _services.Ollama.IsRunning = false;

            ScriptRevisionResult result = await ReviseAsync();

            result.ErrorMessage.ShouldBe(AiProviderService.NOT_SET_UP);
            (result.IsRevised, result.Attempts, result.Request).ShouldBe((false, 0, ""));
        }

        [Fact]
        public async Task A_model_that_refuses_ends_it_and_says_why()
        {
            _services.Ollama.Refuses(HttpStatusCode.BadRequest, "this model cannot answer in a format");

            ScriptRevisionResult result = await ReviseAsync();

            result.IsRevised.ShouldBeFalse();
            result.Attempts.ShouldBe(1);
            result.ErrorMessage.ShouldNotBeNull().ShouldStartWith("The model could not be reached. ");
            result.ErrorMessage.ShouldContain("this model cannot answer in a format");
            _services.Log.Entries.ShouldHaveSingleItem().ShouldStartWith("Warning: The model could not revise the script.");
        }

        // Its script stays what it was: whoever asked gave up.
        [Fact]
        public async Task Giving_up_is_passed_on()
        {
            using CancellationTokenSource giveUp = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            OllamaStream answer = _services.Ollama.StartsWriting();

            Task<ScriptRevisionResult> revising = _services.Service<IScriptRevisionService>().ReviseAsync(_script, INSTRUCTION, null, null, giveUp.Token);
            await answer.AskedAsync();
            await giveUp.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(() => revising);
            _services.Log.Entries.ShouldBeEmpty();
        }
    }
}
