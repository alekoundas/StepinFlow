using Business.FlowScript.Diagnostics;
using Business.FlowScript.Import.Lexing;
using Business.FlowScript.Import.Parsers;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers
{
    /// <summary>
    /// What each line does to the schema, by the section it stands in and the word it starts with.
    /// </summary>
    public sealed class ScriptLineParserTests
    {
        private readonly FlowScriptSchema _schema = new FlowScriptSchema();
        private readonly ScriptLineParser _parser;

        public ScriptLineParserTests()
        {
            _parser = new ScriptLineParser(_schema);
        }

        // The lines one after another, as the scanner hands them over.
        private FlowScriptSchema Read(string lines)
        {
            foreach (ScriptLine line in ScriptLineSplitter.Split(lines))
            {
                line.Tokens = ScriptTokenizer.Tokenize(line);
                _parser.Parse(line);
            }

            return _schema;
        }

        private void ShouldHaveReported(DiagnosticCodeEnum code, int line, int column, string message)
        {
            Diagnostic diagnostic = _schema.Diagnostics.ShouldHaveSingleItem();

            (diagnostic.Code, diagnostic.Severity, diagnostic.Line, diagnostic.Column).ShouldBe((code, DiagnosticSeverityEnum.ERROR, line, column));
            diagnostic.Message.ShouldBe(message);
        }

        // ================================================================
        // The flow's own lines
        // ================================================================

        [Fact]
        public void The_lines_ahead_of_every_section_are_the_flows_own()
        {
            Read("""
                Script Language: v7

                Flow: Login
                Id:   8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111
                Kind: qa test   sub-flow
                """);

            (_schema.ScriptLanguageVersion, _schema.Flow.Name, _schema.Flow.PublicId).ShouldBe((7, "Login", Guid.Parse("8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111")));
            (_schema.HasKind, _schema.Flow.IsQaTest, _schema.Flow.IsSubFlow).ShouldBe((true, true, true));
        }

        [Fact]
        public void A_file_without_a_kind_says_it_has_none()
        {
            Read("Flow: Login\nSteps:\nWait 800ms").HasKind.ShouldBeFalse();
        }

        [Theory]
        [InlineData("not a header", """Unexpected "not".""")]
        [InlineData("Colour: red", """Unexpected "Colour:".""")]
        [InlineData("Wait 800ms", """Unexpected "Wait".""")]
        [InlineData("<[ Browser ]> monitor primary", """Unexpected "<[".""")]
        [InlineData("primary", """Unexpected "primary".""")]
        public void Any_other_line_there_is_refused(string line, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((1, message));
        }

        [Theory]
        [InlineData("Areas:", """Unexpected "Flow:", expected "<[".""")]
        [InlineData("Steps:", """Unexpected "Flow:".""")]
        public void A_line_of_the_flows_own_under_a_section_is_refused(string section, string message)
        {
            Read(section);

            TestLine.Refusal(() => Read("Flow: Login")).ShouldBe((1, message));
        }

        // ================================================================
        // The description
        // ================================================================

        // A blank line in it is a bare #, and one in the file is only layout.
        [Fact]
        public void Each_comment_under_Description_is_a_line_of_it()
        {
            Read("""
                Description:
                  # Logs in.

                #
                    # Steps: open, then sign in
                Steps:
                Wait 800ms
                """);

            _schema.Flow.Description.ShouldBe("Logs in.\n\nSteps: open, then sign in");
            _schema.Steps.Single().CodeComment.ShouldBeEmpty();
            _schema.Diagnostics.ShouldBeEmpty();
        }

        [Fact]
        public void Anything_else_under_Description_is_refused()
        {
            Read("Description:");

            TestLine.Refusal(() => Read("  Logs in.")).ShouldBe((3, """Unexpected "Logs", expected "#"."""));
        }

        // ================================================================
        // The rows the header declares
        // ================================================================

        // The very rows their lines made, in the order of the file.
        [Fact]
        public void Every_name_is_linked_to_the_row_declared_above()
        {
            Read("""
                Areas:
                  <[ Browser ]>  monitor primary
                  <[ Badge ]>    inside <[ Browser ]> ratio 0 0 size 1 1
                Points:
                  <[ Corner ]>   inside <[ Badge ]> offset 1 2
                Inputs:
                  <[ email ]>
                  <[ password ]> secret
                Templates:
                  <[ login.png ]> click 1 2
                Steps:
                Find Image <[ Login ]> template <[ login.png ]> in <[ Browser ]>
                Drag at <[ Login ]> to point <[ Corner ]>
                """);

            _schema.Diagnostics.ShouldBeEmpty();
            _schema.Areas.Select(x => x.Name).ShouldBe(["Browser", "Badge"]);
            _schema.Areas[1].ParentFlowArea.ShouldBeSameAs(_schema.Areas[0]);
            _schema.Points.Single().FlowArea.ShouldBeSameAs(_schema.Areas[1]);
            _schema.Inputs.Select(x => (x.Name, x.OrderNumber)).ShouldBe([("email", 0), ("password", 1)]);

            FlowStep find = _schema.Steps[0];
            find.FlowArea.ShouldBeSameAs(_schema.Areas[0]);
            find.FlowStepTemplates.Single().FlowTemplate.ClickOffsetY.ShouldBe(2);
            _schema.Steps[1].FlowStepReference.ShouldBeSameAs(find);
            _schema.Steps[1].FlowPointEnd.ShouldBeSameAs(_schema.Points[0]);
        }

        [Theory]
        [InlineData("Areas:\n  <[ A ]> monitor primary\n  <[ A ]> window process <[ A ]>", DiagnosticCodeEnum.NAME_DUPLICATE, 6)]
        [InlineData("Points:\n  <[ A ]> on screen offset 1 2\n  <[ A ]> on screen offset 1 2", DiagnosticCodeEnum.NAME_DUPLICATE, 6)]
        [InlineData("Inputs:\n  <[ A ]>\n  <[ A ]> default <[ x ]>", DiagnosticCodeEnum.NAME_DUPLICATE, 6)]
        [InlineData("Discord Bots:\n  <[ A ]>\n  <[ A ]>", DiagnosticCodeEnum.DISCORD_BOT_DUPLICATE, 6)]
        [InlineData("Templates:\n  <[ a.png ]> click 1 2\n  <[ a.png ]> click 3 4", DiagnosticCodeEnum.TEMPLATE_DUPLICATE, 3)]
        [InlineData("Steps:\nLoop <[ A ]> forever\nLoop <[ A ]> forever", DiagnosticCodeEnum.NAME_DUPLICATE, 9)]
        [InlineData("Steps:\n## A\n## A", DiagnosticCodeEnum.NAME_DUPLICATE, 4)]
        public void A_name_used_twice_is_reported_on_the_second_line(string lines, DiagnosticCodeEnum code, int column)
        {
            Diagnostic diagnostic = Read(lines).Diagnostics.ShouldHaveSingleItem();

            (diagnostic.Code, diagnostic.Line, diagnostic.Column).ShouldBe((code, 3, column));
        }

        // At the word, not at an area called main.
        [Fact]
        public void Each_further_main_area_is_reported_at_its_word_and_kept()
        {
            Read("Areas:\n  <[ Shop ]>  main  monitor primary\n  <[ main ]>  main  monitor primary\n  <[ Till ]>  main  monitor primary");

            _schema.Diagnostics.Select(x => (x.Code, x.Severity, x.Line, x.Column, x.Message)).ShouldBe(
            [
                (DiagnosticCodeEnum.AREA_MAIN_DUPLICATE, DiagnosticSeverityEnum.ERROR, 3, 15, "\"Shop\" is already the main area, and a flow works in one window."),
                (DiagnosticCodeEnum.AREA_MAIN_DUPLICATE, DiagnosticSeverityEnum.ERROR, 4, 15, "\"Shop\" is already the main area, and a flow works in one window."),
            ]);
            _schema.Areas.Select(x => x.Name).ShouldBe(["Shop", "main", "Till"]);
        }

        // ================================================================
        // Comments
        // ================================================================

        [Fact]
        public void A_comment_belongs_to_the_step_below_it()
        {
            Read("""
                Steps:
                # A fresh profile,

                #
                # every time.
                Loop <[ Retry ]> forever
                 Wait 800ms
                 # Off for now.
                 Disabled Wait 900ms
                """);

            _schema.Steps.Select(x => x.CodeComment).ShouldBe(["A fresh profile,\n\nevery time.", "", "Off for now."]);
            _schema.Diagnostics.ShouldBeEmpty();
        }

        // Above anything else it belongs to nothing, and is left out where it was written rather than
        // handed to a step further down.
        [Theory]
        [InlineData("# first\nFlow: Login\nSteps:\nWait 800ms", 1, 1)]
        [InlineData("Flow: Login\n  # first\n  # second\nSteps:\nWait 800ms", 2, 3)]
        [InlineData("Areas:\n  # first\n  <[ A ]> monitor primary\nSteps:\nWait 800ms", 2, 3)]
        [InlineData("Steps:\n# first\nAreas:\nSteps:\nWait 800ms", 2, 1)]
        [InlineData("Steps:\nWait 800ms\n# first\n# second", 3, 1)]
        public void A_comment_with_no_step_below_it_is_left_out_with_one_warning(string lines, int line, int column)
        {
            Read(lines);
            _parser.Finish();

            Diagnostic diagnostic = _schema.Diagnostics.ShouldHaveSingleItem();
            (diagnostic.Code, diagnostic.Severity, diagnostic.Line, diagnostic.Column).ShouldBe((DiagnosticCodeEnum.COMMENT_UNATTACHED, DiagnosticSeverityEnum.WARNING, line, column));
            diagnostic.Message.ShouldBe("A comment belongs to the step below it, and nothing below this one is a step, so it was left out.");
            _schema.Steps.Single().CodeComment.ShouldBeEmpty();
        }

        [Fact]
        public void A_comment_left_out_is_reported_ahead_of_what_is_wrong_in_the_line_below_it()
        {
            Read("Areas:\n  <[ A ]> monitor primary\n  # first\n  <[ A ]> monitor primary");

            _schema.Diagnostics.Select(x => (x.Code, x.Line)).ShouldBe([(DiagnosticCodeEnum.COMMENT_UNATTACHED, 3), (DiagnosticCodeEnum.NAME_DUPLICATE, 4)]);
        }

        // ================================================================
        // Steps
        // ================================================================

        public static TheoryData<string, FlowStepTypeEnum> StepLines { get; } = new TheoryData<string, FlowStepTypeEnum>
        {
            { "Wait 800ms", FlowStepTypeEnum.WAIT },
            { "Loop <[ x ]> forever", FlowStepTypeEnum.LOOP },
            { "Break out of <[  ]>", FlowStepTypeEnum.BREAK },
            { "Shell <[ x ]> <[ echo 1 ]>", FlowStepTypeEnum.SYSTEM_COMMAND },
            { "System SLEEP_PC", FlowStepTypeEnum.SYSTEM_ACTION },
            { "Sub Flow <[ x ]> <[ Checkout ]>", FlowStepTypeEnum.SUB_FLOW },
            { "Notify <[ x ]>", FlowStepTypeEnum.NOTIFY },
            { "End Execution passed", FlowStepTypeEnum.END_EXECUTION },
            { "## x", FlowStepTypeEnum.STAGE_MARKER },
            { "Drag at <[  ]> to <[  ]>", FlowStepTypeEnum.CURSOR_DRAG },
            { "Click", FlowStepTypeEnum.CURSOR_CLICK },
            { "Scroll down 3", FlowStepTypeEnum.CURSOR_SCROLL },
            { "Move to <[  ]>", FlowStepTypeEnum.CURSOR_RELOCATE },
            { "Focus Window <[ x ]> <[  ]>", FlowStepTypeEnum.WINDOW_FOCUS },
            { "Resize Window <[ x ]> <[  ]> size 1 2", FlowStepTypeEnum.WINDOW_RESIZE },
            { "Move Window <[ x ]> <[  ]> to <[  ]>", FlowStepTypeEnum.WINDOW_RELOCATE },
            { "Close Window <[ x ]> <[  ]>", FlowStepTypeEnum.WINDOW_CLOSE },
            { "Press <[ Enter ]>", FlowStepTypeEnum.KEYBOARD_INPUT },
            { "Find Image <[ x ]>", FlowStepTypeEnum.SEARCH_IMAGE },
            { "Check Text <[ x ]> is empty", FlowStepTypeEnum.SEARCH_TEXT },
            { "Check Value <[ x ]> <[  ]> is empty", FlowStepTypeEnum.CHECK_VALUE },
            { "Success:", FlowStepTypeEnum.SUCCESS },
            { "Failure:", FlowStepTypeEnum.FAILURE },
        };

        [Theory]
        [MemberData(nameof(StepLines))]
        public void The_word_a_line_starts_with_is_the_step_it_makes(string line, FlowStepTypeEnum type)
        {
            Read("Steps:\n" + line).Steps.ShouldHaveSingleItem().FlowStepType.ShouldBe(type);
            _schema.Diagnostics.ShouldBeEmpty();
        }

        [Fact]
        public void Every_type_of_step_has_a_line_here()
        {
            Enum.GetValues<FlowStepTypeEnum>().Except(StepLines.Select(x => x.Data.Item2)).ShouldBeEmpty();
        }

        [Theory]
        [InlineData("Fnid Image <[ x ]>", """Unexpected "Fnid".""")]
        [InlineData("800ms", """Unexpected "800ms".""")]
        [InlineData("<[ x ]>", """Unexpected "<[".""")]
        [InlineData("to <[ x ]>", """Unexpected "to".""")]
        public void A_line_that_starts_with_no_step_is_refused_at_its_first_word(string line, string message)
        {
            Read("Steps:");

            TestLine.Refusal(() => Read(line)).ShouldBe((1, message));
            _schema.Steps.ShouldBeEmpty();
        }

        [Theory]
        [InlineData("Disabled Wait 800ms", true)]
        [InlineData("Wait 800ms", false)]
        public void A_disabled_step_is_the_word_before_its_line(string line, bool isDisabled)
        {
            Read("Steps:\n" + line).Steps.ShouldHaveSingleItem().ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 800, IsDisabled = isDisabled });
        }

        // A branch goes with its check, and a stage does nothing to leave out.
        [Theory]
        [InlineData("Disabled", "Unexpected end of the line.", 9)]
        [InlineData("Disabled Fnid Image <[ x ]>", """Unexpected "Fnid".""", 10)]
        [InlineData("Disabled Success:", """Unexpected "Success:".""", 10)]
        [InlineData("Disabled Failure:", """Unexpected "Failure:".""", 10)]
        [InlineData("Disabled ## Sign in", """Unexpected "##".""", 10)]
        [InlineData("Disabled Disabled Wait 800ms", """Unexpected "Disabled".""", 10)]
        public void Only_a_step_that_can_be_disabled_follows_the_word(string line, string message, int column)
        {
            Read("Steps:");

            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }

        // ================================================================
        // What the import finds outside the file
        // ================================================================

        // Another flow, which nothing in this file declares.
        [Fact]
        public void A_sub_flow_is_kept_beside_its_step_as_its_line_names_it()
        {
            Read("""
                Steps:
                Sub Flow <[ Pay ]> <[ Checkout ]> id <[ 3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d ]>
                Sub Flow <[ Leave ]> <[ Sign out ]>
                Wait 800ms
                """);

            _schema.SubFlows[_schema.Steps[0]].ShouldBeEquivalentTo(new SubFlowReference { Name = "Checkout", PublicId = Guid.Parse("3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d"), Line = 2 });
            _schema.SubFlows[_schema.Steps[1]].ShouldBeEquivalentTo(new SubFlowReference { Name = "Sign out", PublicId = null, Line = 3 });
            _schema.SubFlows.Count.ShouldBe(2);
            _schema.Steps.ShouldAllBe(x => x.SubFlow == null);
        }

        // A bot is this machine's. Its one line stands for every step that sends through it.
        [Fact]
        public void A_bot_is_kept_beside_its_step_as_the_header_lists_it()
        {
            Read("""
                Discord Bots:
                  <[ Night shift ]>
                  <[ Alerts ]>
                Steps:
                Notify <[ first ]> through <[ alerts ]>
                Notify <[ second ]> through <[ Alerts ]>
                Notify <[ third ]>
                """);

            DiscordBotReference bot = _schema.DiscordBots[_schema.Steps[0]];
            bot.ShouldBeEquivalentTo(new DiscordBotReference { Name = "Alerts", Line = 3 });
            _schema.DiscordBots[_schema.Steps[1]].ShouldBeSameAs(bot);
            _schema.DiscordBots.Count.ShouldBe(2);
            _schema.Steps.ShouldAllBe(x => x.DiscordBot == null);
        }

        // ================================================================
        // The tree
        // ================================================================

        // Each step as its name, the step it sits under and its place there.
        private void ShouldBeTheTree(params (string Name, string? Parent, int OrderNumber)[] steps)
        {
            _schema.Steps.Select(x => (x.Name, x.ParentFlowStep?.Name, x.OrderNumber)).ShouldBe(steps);
        }

        [Fact]
        public void A_step_sits_under_the_nearest_one_written_less_deep()
        {
            Read("""
                Steps:
                Loop <[ A ]> forever
                 Loop <[ B ]> forever
                  Loop <[ C ]> forever
                  Loop <[ D ]> forever
                 Loop <[ E ]> forever
                Loop <[ F ]> forever
                 Loop <[ G ]> forever
                """);

            _schema.Diagnostics.ShouldBeEmpty();
            ShouldBeTheTree(("A", null, 0), ("B", "A", 0), ("C", "B", 0), ("D", "B", 1), ("E", "A", 1), ("F", null, 1), ("G", "F", 0));
        }

        [Theory]
        [InlineData("Steps:\n Loop <[ A ]> forever", 2, 2, 0)]
        [InlineData("Steps:\nLoop <[ A ]> forever\n  Loop <[ B ]> forever", 3, 3, 1)]
        [InlineData("Steps:\nLoop <[ A ]> forever\n Loop <[ B ]> forever\n     Loop <[ C ]> forever", 4, 6, 2)]
        public void A_line_indented_too_far_is_reported_at_its_first_word(string lines, int line, int column, int most)
        {
            Read(lines);

            ShouldHaveReported(DiagnosticCodeEnum.LEADING_SPACES_UNEXPECTED, line, column, $"Indented too far. Each level is one space, so this line can have at most {most}.");
        }

        [Fact]
        public void A_line_indented_too_far_is_kept_so_the_lines_below_find_their_step()
        {
            Read("""
                Steps:
                Loop <[ A ]> forever
                   Loop <[ B ]> forever
                    Loop <[ C ]> forever
                 Loop <[ D ]> forever
                """);

            _schema.Diagnostics.ShouldHaveSingleItem().Line.ShouldBe(3);
            ShouldBeTheTree(("A", null, 0), ("B", "A", 0), ("C", "B", 0), ("D", "A", 1));
        }

        // So the lines under it are not each reported as indented too far.
        [Fact]
        public void A_step_that_cannot_be_read_keeps_its_place()
        {
            Read("Steps:");
            TestLine.Refusal(() => Read("Find Image <[ Login ]> quickly")).Column.ShouldBe(24);
            Read(" Success:\n  Wait 800ms\nWait 900ms");

            _schema.Diagnostics.ShouldBeEmpty();
            _schema.Steps.Select(x => (x.FlowStepType, x.ParentFlowStep?.FlowStepType, x.OrderNumber)).ShouldBe(
            [
                (FlowStepTypeEnum.SEARCH_IMAGE, null, 0),
                (FlowStepTypeEnum.SUCCESS, FlowStepTypeEnum.SEARCH_IMAGE, 0),
                (FlowStepTypeEnum.WAIT, FlowStepTypeEnum.SUCCESS, 0),
                (FlowStepTypeEnum.WAIT, null, 1),
            ]);
        }

        [Theory]
        [InlineData("Steps:\nCheck Value <[ Large ]> <[ {{Large}} ]> is empty", 28)]
        [InlineData("Steps:\nMove to <[ Large ]>\nLoop <[ Large ]> forever", 12)]
        public void A_step_cannot_point_at_itself_or_at_one_below_it(string lines, int column)
        {
            Read(lines);

            ShouldHaveReported(DiagnosticCodeEnum.NAME_UNKNOWN, 2, column, """Nothing above this line is called "Large", so there is no step to point at.""");
        }
    }
}
