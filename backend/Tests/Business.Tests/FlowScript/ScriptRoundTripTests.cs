using Business.FlowScript.Catalogs;
using Business.FlowScript.Export;
using Business.FlowScript.Export.Writers.Steps;
using Business.FlowScript.Import;
using Business.FlowScript.Import.Lexing;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript
{
    /// <summary>
    /// The scanner and the printer are mirrors over one model: what one writes, the other reads back
    /// the same. Neither needs a database.
    /// </summary>
    public sealed class ScriptRoundTripTests
    {
        private static FlowScriptSchema FlowOf(params FlowStep[] steps)
        {
            FlowScriptSchema schema = new FlowScriptSchema { Flow = new Flow { Name = "Shop" } };
            schema.Steps.AddRange(steps);

            return schema;
        }

        private static FlowScriptSchema ThereAndBack(FlowScriptSchema schema)
        {
            FlowScriptSchema read = Scanner.Read(Printer.Write(schema));
            read.Diagnostics.ShouldBeEmpty();

            return read;
        }

        [Fact]
        public void Printing_what_was_read_gives_back_the_same_bytes()
        {
            string first = Printer.Write(SampleFlow.Build());

            Printer.Write(ThereAndBack(SampleFlow.Build())).ShouldBe(first);
        }

        // The round trip proves the printer and the parser agree, not that either is right: a line
        // printed wrong and read back the same wrong way stays green. This file was read and approved.
        [Fact]
        public void The_sample_flow_prints_as_approved()
        {
            ApprovedFile.ShouldMatch(Printer.Write(SampleFlow.Build()), "SampleFlow");
        }

        // ================================================================
        // Every word of the language
        // ================================================================

        [Fact]
        public void Every_step_keyword_is_written_for_its_step_and_read_back_as_it()
        {
            List<string> wrong = new List<string>();

            foreach (ScriptKeyword keyword in ScriptKeywordCatalog.All)
            {
                if (keyword.Type is not FlowStepTypeEnum type)
                    continue;

                FlowStep step = new FlowStep { FlowStepType = type };

                if (keyword.Modifier is SearchModeEnum searchMode)
                    step.SearchMode = searchMode;

                if (keyword.Modifier is KeyboardInputTypeEnum keyboardInputType)
                    step.KeyboardInputType = keyboardInputType;

                if (keyword.Modifier is ShellCommandModeEnum shellCommandMode)
                    step.ShellCommandMode = shellCommandMode;

                string line = Printer.StepWriter(step, new FlowScriptSchema()).Write();
                ScriptToken first = ScriptTokenizer.Tokenize(ScriptLineSplitter.Split(line).Single())[0];
                ScriptKeyword? read = ScriptKeywordCatalog.Get<FlowStepTypeEnum>(first.Value);

                if (first.Value != keyword.Text || read != keyword)
                    wrong.Add($"{keyword.Text}: written \"{line}\", read back as \"{read?.Text}\"");
            }

            wrong.ShouldBeEmpty();
        }

        [Fact]
        public void Every_condition_comes_back_with_the_values_it_has()
        {
            List<string> wrong = new List<string>();

            foreach (ConditionTypeEnum condition in Enum.GetValues<ConditionTypeEnum>())
            {
                FlowStep step = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, Name = "x", ConditionType = condition, ConditionText = "1", ConditionTextEnd = "9" };
                FlowStep read = ThereAndBack(FlowOf(step)).Steps.Single();

                string expectedText = string.Empty;
                if (condition != ConditionTypeEnum.IS_EMPTY && condition != ConditionTypeEnum.IS_NOT_EMPTY)
                    expectedText = "1";

                string expectedEnd = string.Empty;
                if (condition == ConditionTypeEnum.BETWEEN)
                    expectedEnd = "9";

                if (read.ConditionType != condition || read.ConditionText != expectedText || read.ConditionTextEnd != expectedEnd)
                    wrong.Add($"{condition}: read back as {read.ConditionType} \"{read.ConditionText}\" \"{read.ConditionTextEnd}\"");
            }

            wrong.ShouldBeEmpty();
        }

        [Fact]
        public void Every_button_comes_back_with_every_action()
        {
            foreach (CursorButtonTypeEnum button in Enum.GetValues<CursorButtonTypeEnum>())
            {
                foreach (CursorButtonActionTypeEnum action in Enum.GetValues<CursorButtonActionTypeEnum>())
                {
                    FlowStep step = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, CursorButtonType = button, CursorButtonActionType = action };
                    FlowStep read = ThereAndBack(FlowOf(step)).Steps.Single();

                    (read.CursorButtonType, read.CursorButtonActionType).ShouldBe((button, action), new CursorClickWriter(step).Write());
                }
            }
        }

        // ================================================================
        // Whatever someone types into a form
        // ================================================================

        // Nothing inside <[ ]> is escaped, so quotes, backslashes and paths come back as they went out.
        [Theory]
        [InlineData("Login failed: \"bad password\"")]
        [InlineData(@"C:\temp\")]
        [InlineData(@"total: (\d+)")]
        [InlineData(@"\\server\share")]
        [InlineData("a\\\"b")]
        [InlineData(@"\")]
        [InlineData("Καλημέρα # not a comment, {{email}} 日本 🙂")]
        public void Quoted_text_comes_back_as_it_was_written(string message)
        {
            ThereAndBack(FlowOf(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = message })).Steps.Single().Message.ShouldBe(message);
        }

        // Its form is a text area, and a quote ends with its line.
        [Theory]
        [InlineData("first\nsecond", "Notify          <[ first ]>  <[ second ]>")]
        [InlineData("first\n\nthird", "Notify          <[ first ]>  <[  ]>  <[ third ]>")]
        [InlineData("\nsecond", "Notify          <[  ]>  <[ second ]>")]
        [InlineData("first\n", "Notify          <[ first ]>  <[  ]>")]
        [InlineData("\n", "Notify          <[  ]>  <[  ]>")]
        public void A_notify_of_several_lines_is_a_quote_for_each_and_comes_back_line_for_line(string message, string line)
        {
            FlowScriptSchema schema = FlowOf(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = message });

            Printer.Write(schema).ShouldContain(line);
            ThereAndBack(schema).Steps.Single().Message.ShouldBe(message);
        }

        [Fact]
        public void A_notify_saved_with_windows_line_endings_comes_back_with_one_kind()
        {
            ThereAndBack(FlowOf(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "first\r\nsecond" })).Steps.Single().Message.ShouldBe("first\nsecond");
        }

        // One # per line, and a blank line a bare #. Each line is trimmed, as a comment is.
        [Theory]
        [InlineData("Logs in.", "Logs in.")]
        [InlineData("Logs in.\n\nThen adds the backpack.", "Logs in.\n\nThen adds the backpack.")]
        [InlineData("Steps:\n1. open\n2. sign in", "Steps:\n1. open\n2. sign in")]
        [InlineData("# not a heading\n## nor a stage", "# not a heading\n## nor a stage")]
        [InlineData("Opens <[ the menu ]> first", "Opens <[ the menu ]> first")]
        [InlineData("Steps:\n  1. open  ", "Steps:\n1. open")]
        public void The_description_comes_back_line_for_line(string description, string read)
        {
            FlowScriptSchema schema = FlowOf(new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 800 });
            schema.Flow.Description = description;

            ThereAndBack(schema).Flow.Description.ShouldBe(read);
        }

        // Two windows can start out with one name, and the second then gets a number.
        [Fact]
        public void A_break_and_a_notify_reach_a_window_step_by_the_name_its_line_starts_with()
        {
            FlowStep focus = new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_FOCUS, Name = "Focus window 2" };
            FlowStep other = new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_FOCUS, Name = "Focus window", OrderNumber = 1 };
            FlowStep success = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, ParentFlowStep = focus };
            FlowStep notify = new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "m", ParentFlowStep = success, FlowStepReference = focus };
            FlowStep leave = new FlowStep { FlowStepType = FlowStepTypeEnum.BREAK, ParentFlowStep = success, OrderNumber = 1, FlowStepReference = focus };

            FlowScriptSchema schema = ThereAndBack(FlowOf(focus, other, success, notify, leave));

            FlowStep read = schema.Steps.Single(x => x.Name == "Focus window 2");
            schema.Steps.Single(x => x.FlowStepType == FlowStepTypeEnum.NOTIFY).FlowStepReference.ShouldBeSameAs(read);
            schema.Steps.Single(x => x.FlowStepType == FlowStepTypeEnum.BREAK).FlowStepReference.ShouldBeSameAs(read);
        }
    }
}
