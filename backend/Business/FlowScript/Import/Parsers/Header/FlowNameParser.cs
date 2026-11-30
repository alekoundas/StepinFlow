using Business.FlowScript.Diagnostics;
using Business.FlowScript.Enums;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Helpers;

namespace Business.FlowScript.Import.Parsers.Header
{
    internal sealed class FlowNameParser : BaseParser<string>
    {
        public FlowNameParser(IReadOnlyList<ScriptToken> tokens) : base(tokens)
        {
        }

        public override string Parse()
        {
            // Flow:    Login and add to cart
            ExpectKeyword(ScriptSymbolEnum.FLOWFIELD_NAME);
            ScriptToken at = CurrentToken;
            string name = ExtractText();
            string? error = FileNameHelper.Validate(name);
            if (error != null)
                throw new ScriptSyntaxException(Diagnostic.Error(DiagnosticCodeEnum.FLOW_NAME_INVALID, at.Line, at.Column, error));

            ExpectEnd();


            return name;
        }
    }
}
