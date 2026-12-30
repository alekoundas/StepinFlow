using Business.FlowScript.Diagnostics;
using Business.FlowScript.Export;
using Business.FlowScript.Import;
using Business.FlowScript.Models;
using Core.Enums;

namespace Business.Tests.FlowScript.Import
{
    /// <summary>
    /// A whole file read in one go, and every mistake in it reported where it stands.
    /// </summary>
    public sealed class ScannerTests
    {
        // The smallest script that earns each code, its mistake on the last line.
        public static TheoryData<DiagnosticCodeEnum, string> Mistakes { get; } = new TheoryData<DiagnosticCodeEnum, string>
        {
            { DiagnosticCodeEnum.TOKEN_UNEXPECTED, "Steps:\nWait soon" },
            { DiagnosticCodeEnum.SCRIPT_LANGUAGE_NEWER, "Script Language: v2" },
            { DiagnosticCodeEnum.FLOW_NAME_INVALID, "Flow: Is it up?" },
            { DiagnosticCodeEnum.TEMPLATE_UNKNOWN, "Steps:\nFind Image <[ x ]> template <[ a.png ]>" },
            { DiagnosticCodeEnum.TEMPLATE_DUPLICATE, "Templates:\n  <[ a.png ]> click 1 2\n  <[ a.png ]> click 3 4" },
            { DiagnosticCodeEnum.TEMPLATE_NOT_PNG, "Templates:\n  <[ logo.jpg ]> click 1 2" },
            { DiagnosticCodeEnum.LEADING_SPACES_UNEXPECTED, "Steps:\n Wait 800ms" },
            { DiagnosticCodeEnum.COMMENT_UNATTACHED, "Steps:\nWait 800ms\n# nothing below" },
            { DiagnosticCodeEnum.NAME_UNKNOWN, "Steps:\nMove to <[ Nobody ]>" },
            { DiagnosticCodeEnum.NAME_DUPLICATE, "Steps:\n## Sign in\n## Sign in" },
            { DiagnosticCodeEnum.AREA_TOO_DEEP, "Areas:\n  <[ A ]> monitor primary\n  <[ B ]> inside <[ A ]> offset 1 2 size 3 4\n  <[ C ]> inside <[ B ]> offset 1 2 size 3 4" },
            { DiagnosticCodeEnum.AREA_MAIN_DUPLICATE, "Areas:\n  <[ A ]> main monitor primary\n  <[ B ]> main monitor primary" },
            { DiagnosticCodeEnum.DISCORD_BOT_UNDECLARED, "Steps:\nNotify <[ done ]> through <[ Alerts ]>" },
            { DiagnosticCodeEnum.DISCORD_BOT_DUPLICATE, "Discord Bots:\n  <[ Alerts ]>\n  <[ alerts ]>" },
        };

        [Theory]
        [MemberData(nameof(Mistakes))]
        public void Each_mistake_is_reported_with_its_code_and_line(DiagnosticCodeEnum code, string lines)
        {
            Diagnostic diagnostic = Scanner.Read("Flow: Login\n" + lines).Diagnostics.ShouldHaveSingleItem();

            (diagnostic.Code, diagnostic.Line).ShouldBe((code, 1 + lines.Split('\n').Length));
        }

        [Fact]
        public void Every_code_the_script_can_produce_has_a_case_here()
        {
            HashSet<DiagnosticCodeEnum> covered = Mistakes.Select(x => x.Data.Item1).ToHashSet();

            // Reported at the start of the file, below.
            covered.Add(DiagnosticCodeEnum.FLOW_LINE_MISSING);

            // Raised by an import, for what it finds outside the file (FlowScriptServiceTests, FlowDataServiceTests).
            covered.Add(DiagnosticCodeEnum.FILE_MISSING);
            covered.Add(DiagnosticCodeEnum.FLOW_NAME_TAKEN);
            covered.Add(DiagnosticCodeEnum.SUB_FLOW_UNKNOWN);
            covered.Add(DiagnosticCodeEnum.SUB_FLOW_NOT_CALLABLE);
            covered.Add(DiagnosticCodeEnum.DISCORD_BOT_UNKNOWN);

            // Raised by ScriptRevisionService, against the script the model was given (ScriptRevisionServiceTests).
            covered.Add(DiagnosticCodeEnum.ANSWER_UNREADABLE);
            covered.Add(DiagnosticCodeEnum.FLOW_CHANGED);
            covered.Add(DiagnosticCodeEnum.TEMPLATE_NOT_CUT);
            covered.Add(DiagnosticCodeEnum.INPUT_NOT_RENAMED);
            covered.Add(DiagnosticCodeEnum.DISCORD_BOT_NOT_GIVEN);

            Enum.GetValues<DiagnosticCodeEnum>().Except(covered).ShouldBeEmpty();
        }

        // One mistake hides no other, and what can be read is.
        [Fact]
        public void The_lines_after_a_mistake_are_still_read()
        {
            FlowScriptSchema schema = Scanner.Read("""
                Flow: Login
                Colour: red
                Areas:
                  <[ Browser ]> floating
                  <[ Screen ]> monitor primary
                Steps:
                Wait soon
                Wait 800ms
                Move to <[ Nobody ]>
                """);

            schema.Diagnostics.Select(x => (x.Line, x.Column, x.Code)).ShouldBe(
            [
                (2, 1, DiagnosticCodeEnum.TOKEN_UNEXPECTED),
                (4, 17, DiagnosticCodeEnum.TOKEN_UNEXPECTED),
                (7, 6, DiagnosticCodeEnum.TOKEN_UNEXPECTED),
                (9, 12, DiagnosticCodeEnum.NAME_UNKNOWN),
            ]);
            schema.Areas.Select(x => x.Name).ShouldBe(["Screen"]);
            schema.Steps.Select(x => (x.FlowStepType, x.WaitForMilliseconds)).ShouldBe([(FlowStepTypeEnum.WAIT, 0), (FlowStepTypeEnum.WAIT, 800), (FlowStepTypeEnum.CURSOR_RELOCATE, 0)]);
        }

        // Every line the printer writes, with one word too many: whatever the line is, the word is
        // reported rather than dropped. Comments, stage headings and the flow's name are free text.
        [Fact]
        public void A_word_left_over_on_any_line_is_reported()
        {
            string[] lines = Printer.Write(SampleFlow.Build()).Split('\n');
            List<string> silent = new List<string>();

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd();
                if (line.Length == 0 || line.TrimStart().StartsWith('#') || line.StartsWith("Flow:", StringComparison.Ordinal))
                    continue;

                string[] changed = (string[])lines.Clone();
                changed[i] = line + " extra";

                if (!Scanner.Read(string.Join('\n', changed)).Diagnostics.Any(x => x.Line == i + 1))
                    silent.Add(line);
            }

            silent.ShouldBeEmpty();
        }

        [Fact]
        public void A_file_reads_the_same_with_every_kind_of_line_ending()
        {
            string script = Printer.Write(SampleFlow.Build()).ReplaceLineEndings("\n");
            string read = Printer.Write(Scanner.Read(script));

            Printer.Write(Scanner.Read(script.ReplaceLineEndings("\r\n"))).ShouldBe(read);
            Printer.Write(Scanner.Read(script.ReplaceLineEndings("\r"))).ShouldBe(read);
        }

        // ================================================================
        // The language, and the flow's name
        // ================================================================

        // What follows is in a language this app does not know, so reading on would only add noise.
        [Fact]
        public void A_newer_script_language_is_refused_without_reading_further()
        {
            FlowScriptSchema schema = Scanner.Read("\nScript Language: v2\nFlow: Login\nSteps:\nFrobnicate everything");

            Diagnostic diagnostic = schema.Diagnostics.ShouldHaveSingleItem();
            (diagnostic.Code, diagnostic.Severity, diagnostic.Line, diagnostic.Column).ShouldBe((DiagnosticCodeEnum.SCRIPT_LANGUAGE_NEWER, DiagnosticSeverityEnum.ERROR, 2, 1));
            diagnostic.Message.ShouldBe("The file is in script language v2, and this StepinFlow reads up to v1. Update StepinFlow to open it.");
            schema.Flow.Name.ShouldBeEmpty();
        }

        [Theory]
        [InlineData("Script Language: v1\nFlow: Login\nSteps:\nWait 800ms")]
        [InlineData("Flow: Login\nSteps:\nWait 800ms")]
        public void A_file_in_the_language_it_reads_and_one_that_names_none_are_read(string script)
        {
            FlowScriptSchema schema = Scanner.Read(script);

            schema.Diagnostics.ShouldBeEmpty();
            (schema.ScriptLanguageVersion, schema.Steps.Count).ShouldBe((1, 1));
        }

        [Theory]
        [InlineData("")]
        [InlineData("\n\n")]
        [InlineData("Steps:\nWait 800ms")]
        public void A_file_with_no_flow_line_is_refused_at_its_start(string script)
        {
            Diagnostic diagnostic = Scanner.Read(script).Diagnostics.ShouldHaveSingleItem();

            (diagnostic.Code, diagnostic.Severity, diagnostic.Line, diagnostic.Column).ShouldBe((DiagnosticCodeEnum.FLOW_LINE_MISSING, DiagnosticSeverityEnum.ERROR, 1, 1));
            diagnostic.Message.ShouldBe("""The file has no "Flow:" line, so there is no flow to import.""");
        }

        // Refused on its own line, and not called missing as well.
        [Theory]
        [InlineData("Flow:")]
        [InlineData("Flow: Login: smoke")]
        public void A_flow_name_no_file_can_have_is_one_mistake(string line)
        {
            Scanner.Read(line + "\nSteps:\nWait 800ms").Diagnostics.ShouldHaveSingleItem().Code.ShouldBe(DiagnosticCodeEnum.FLOW_NAME_INVALID);
        }
    }
}
