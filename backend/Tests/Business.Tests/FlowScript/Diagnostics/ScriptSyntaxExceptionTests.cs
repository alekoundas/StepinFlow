using Business.FlowScript.Diagnostics;
using Business.FlowScript.Enums;
using Business.FlowScript.Models;
using Core.Enums;

namespace Business.Tests.FlowScript.Diagnostics
{
    public sealed class ScriptSyntaxExceptionTests
    {
        private static string MessageOf(ScriptToken token, params string[] expected)
        {
            return ScriptSyntaxException.Unexpected(token, expected).Message;
        }

        [Fact]
        public void A_word_out_of_place_is_told_with_what_could_stand_there()
        {
            ScriptToken word = new ScriptToken(ScriptTokenKindEnum.UNKNOWN, "quickly", 4, 11);

            MessageOf(word).ShouldBe("""Unexpected "quickly".""");
            MessageOf(word, "a number").ShouldBe("""Unexpected "quickly", expected a number.""");
            MessageOf(word, "a number", "\"forever\"").ShouldBe("""Unexpected "quickly", expected a number or "forever".""");
            MessageOf(word, "\"in\"", "\"match\"", "the end of the line").ShouldBe("""Unexpected "quickly", expected "in", "match" or the end of the line.""");
        }

        [Fact]
        public void What_could_stand_there_is_said_once()
        {
            MessageOf(new ScriptToken(ScriptTokenKindEnum.UNKNOWN, "quickly", 4, 11), "\"to\"", "\"at\"", "\"to\"").ShouldBe("""Unexpected "quickly", expected "to" or "at".""");
        }

        [Fact]
        public void A_line_that_stops_too_early_is_told_so()
        {
            MessageOf(new ScriptToken(ScriptTokenKindEnum.END_OF_LINE, string.Empty, 4, 11), "a number").ShouldBe("Unexpected end of the line, expected a number.");
            MessageOf(new ScriptToken(ScriptTokenKindEnum.QUOTE, string.Empty, 4, 11), "a number").ShouldBe("""Unexpected "", expected a number.""");
        }

        // The scanner reports it where the word stands and reads on.
        [Fact]
        public void It_carries_the_error_the_page_shows()
        {
            ScriptSyntaxException exception = ScriptSyntaxException.Unexpected(new ScriptToken(ScriptTokenKindEnum.UNKNOWN, "quickly", 4, 11), []);

            (exception.Diagnostic.Code, exception.Diagnostic.Severity, exception.Diagnostic.Line, exception.Diagnostic.Column).ShouldBe((DiagnosticCodeEnum.TOKEN_UNEXPECTED, DiagnosticSeverityEnum.ERROR, 4, 11));
            exception.Diagnostic.Message.ShouldBe(exception.Message);
        }
    }
}
