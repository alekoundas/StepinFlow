using Business.FlowScript.Diagnostics;
using Business.FlowScript.Enums;
using Business.FlowScript.Import.Lexing;
using Business.FlowScript.Models;
using Core.Enums;

namespace Business.Tests.FlowScript.Import.Parsers
{
    /// <summary>
    /// One line of a script, cut as its parser is handed it, and refused as its parser refuses it.
    /// </summary>
    internal static class TestLine
    {
        public static IReadOnlyList<ScriptToken> Tokens(string line)
        {
            return ScriptTokenizer.Tokenize(ScriptLineSplitter.Split(line).Single());
        }

        /// <summary>
        /// A line whose word takes the rest of it, cut with that text twice. The tokenizer never does,
        /// and a parser takes nothing on trust.
        /// </summary>
        public static IReadOnlyList<ScriptToken> TokensWithTextTwice(string line)
        {
            List<ScriptToken> tokens = Tokens(line).ToList();
            tokens.Insert(1, tokens.Single(x => x.Kind == ScriptTokenKindEnum.QUOTE));

            return tokens;
        }

        /// <summary>Where the parser stopped, and what it said.</summary>
        public static (int Column, string Message) Refusal<TResult>(Func<TResult> parse)
        {
            Diagnostic diagnostic = Should.Throw<ScriptSyntaxException>(() => { parse(); }).Diagnostic;
            (diagnostic.Code, diagnostic.Severity, diagnostic.Line).ShouldBe((DiagnosticCodeEnum.TOKEN_UNEXPECTED, DiagnosticSeverityEnum.ERROR, 1));

            return (diagnostic.Column, diagnostic.Message);
        }
    }
}
