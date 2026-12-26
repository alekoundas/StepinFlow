using Business.Ai.AiDocuments;
using Business.FlowScript;
using Business.FlowScript.Import;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos.FlowScript;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai.AiDocuments
{
    /// <summary>
    /// The flows the model is shown as examples. One that stopped reading after a format change
    /// would teach the model lines the app refuses, so every one is scanned as an import is.
    /// </summary>
    public sealed class FlowExamplesTests
    {
        // Every example in the folder, so one added later is held to this without being listed here.
        public static TheoryData<string> Examples()
        {
            return [.. AiDocumentsReader.DocumentNamesIn("Examples")];
        }

        [Theory]
        [MemberData(nameof(Examples))]
        public void Every_flow_in_an_example_reads_cleanly(string document)
        {
            string text = AiDocumentsReader.ReadDocument(document);
            List<string> fences = text.Replace("\r\n", "\n").Split('\n')
                .Where(x => x.StartsWith("```" + FlowExamples.FINISHED, StringComparison.Ordinal))
                .Select(x => x.TrimEnd()[3..])
                .ToList();

            fences.ShouldContain(FlowExamples.FINISHED);

            foreach (string fence in fences)
            {
                FlowScriptSchema schema = Scanner.Read(FlowExamples.ScriptOf(text, fence));

                List<string> said = schema.Diagnostics.Select(x => $"{fence} line {x.Line}: {x.Severity} {x.Code} {x.Message}").ToList();
                said.ShouldBeEmpty();
            }
        }

        // As an import would save it, its validation included. A Discord bot is the machine's own, so
        // no example names one, and a text search's OCR language is picked in the step's form, so
        // every import is missing those two.
        [Theory]
        [MemberData(nameof(Examples))]
        public async Task Every_finished_example_imports_with_nothing_wrong_in_it(string document)
        {
            await using TestServices services = new TestServices();
            string script = FlowExamples.ScriptOf(AiDocumentsReader.ReadDocument(document), FlowExamples.FINISHED);

            Dictionary<string, byte[]> pictures = Scanner.Read(script).Steps
                .SelectMany(x => x.FlowStepTemplates)
                .Select(x => x.FlowTemplate.Name)
                .Distinct()
                .ToDictionary(x => x, x => new byte[] { 1 });

            FlowScriptImportResultDto imported = await services.Service<IFlowScriptService>().ImportTextAsync(script, pictures, Ct);

            imported.IsSuccess.ShouldBeTrue();
            imported.Warnings.ShouldBeEmpty();
            imported.Validation.ShouldNotBeNull().Issues
                .Where(x => x.Code != FlowValidationCodeEnum.DISCORD_BOT_MISSING)
                .Select(x => $"{x.FlowStepName}: {x.Severity} {x.Code} {x.Message}")
                .ShouldBeEmpty();
        }

        [Fact]
        public void A_game_is_shown_the_game_and_anything_else_the_website()
        {
            FlowExamples.DocumentFor(new FlowArea { Type = FlowAreaTypeEnum.APPLICATION, ScalesWith = ScalesWithEnum.AREA }).ShouldBe(FlowExamples.GAME);
            FlowExamples.DocumentFor(new FlowArea { Type = FlowAreaTypeEnum.APPLICATION, ScalesWith = ScalesWithEnum.DPI }).ShouldBe(FlowExamples.WEBSITE);
            FlowExamples.DocumentFor(new FlowArea { Type = FlowAreaTypeEnum.BROWSER_TAB, ScalesWith = ScalesWithEnum.AREA }).ShouldBe(FlowExamples.WEBSITE);
            FlowExamples.DocumentFor(null).ShouldBe(FlowExamples.WEBSITE);
        }

        // The draft before the fix is for a person reading the example, not a flow to copy.
        [Fact]
        public void A_request_carries_the_finished_flow_and_never_the_one_as_recorded()
        {
            string request = FlowExamples.ForRequest(new FlowArea { Type = FlowAreaTypeEnum.BROWSER_TAB });

            request.ShouldStartWith("An example: a finished flow a person built by hand");
            request.ShouldContain("<[ Read the price ]>");
            request.ShouldNotContain("Check 104.12");
            request.ShouldBe(FlowExamples.ForRequest(FlowExamples.WEBSITE));
            FlowExamples.ForRequest(FlowExamples.GAME).ShouldContain("Firestone");
        }

        // What a recording's words are written like: a small model copies better than it follows.
        [Fact]
        public void A_recording_s_words_are_shown_how_a_finished_flow_names_its_searches()
        {
            FlowScriptSchema example = Scanner.Read(FlowExamples.ScriptOf(AiDocumentsReader.ReadDocument(FlowExamples.WEBSITE), FlowExamples.FINISHED));
            string words = FlowExamples.WordsOf(example);

            words.ShouldContain("- Read the price: The price changes from one execution to the next");
            words.ShouldContain("Not found: no crude oil price was shown within 10 seconds");
            words.ShouldContain("never its names");
            words.ShouldNotContain("Check 104.12");
        }

        // More is only longer to read on a CPU.
        [Fact]
        public void A_long_flow_shows_its_first_eight_searches_and_what_each_has_to_say()
        {
            FlowScriptSchema example = new FlowScriptSchema();
            for (int i = 0; i < 9; i++)
                example.Steps.Add(new FlowStep { Name = $"Find {i}", FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE });

            example.Steps[0].CodeComment = "The first\nof   them.";
            example.Steps.Insert(0, new FlowStep { Name = "Wait", FlowStepType = FlowStepTypeEnum.WAIT });

            // An end that says why, a failure that ends nothing, and an end with nothing to say.
            FlowStep said = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, ParentFlowStep = example.Steps[4] };
            FlowStep caught = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, ParentFlowStep = example.Steps[2] };
            FlowStep ended = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, ParentFlowStep = example.Steps[3] };
            example.Steps.AddRange(
            [
                said,
                new FlowStep { FlowStepType = FlowStepTypeEnum.END_EXECUTION, ParentFlowStep = said, Message = "It never showed." },
                caught,
                ended,
                new FlowStep { FlowStepType = FlowStepTypeEnum.END_EXECUTION, ParentFlowStep = ended },
            ]);

            FlowExamples.WordsOf(example).Split('\n').Where(x => x.StartsWith('-')).ShouldBe(
                ["- Find 0: The first of them.", "- Find 1", "- Find 2", "- Find 3 Not found: It never showed.", "- Find 4", "- Find 5", "- Find 6", "- Find 7"]);
        }

        [Fact]
        public void A_flow_that_searches_for_nothing_has_no_words_to_show()
        {
            FlowExamples.WordsOf(new FlowScriptSchema()).ShouldBeEmpty();
        }

        [Theory]
        [InlineData("```sflw\nWait\nClick\n```")]
        [InlineData("```sflw recorded\nMove\n```\n```sflw\nWait\nClick\n```\nAnd more.")]
        public void The_finished_flow_is_the_lines_between_its_own_fences(string document)
        {
            FlowExamples.ScriptOf(document, FlowExamples.FINISHED).ShouldBe("Wait\nClick");
        }

        // Caught here when an example is written, not when a person asks for a draft.
        [Theory]
        [InlineData("# Example\n\nNo flow.", "The example has no block fenced as sflw.")]
        [InlineData("# Example\n\n```sflw recorded\nflow\n```", "The example has no block fenced as sflw.")]
        [InlineData("# Example\n\n```sflw\nflow", "The example's sflw block is never closed.")]
        public void An_example_without_its_finished_flow_is_refused(string document, string error)
        {
            Should.Throw<InvalidOperationException>(() => FlowExamples.ScriptOf(document, FlowExamples.FINISHED)).Message.ShouldBe(error);
        }
    }
}
