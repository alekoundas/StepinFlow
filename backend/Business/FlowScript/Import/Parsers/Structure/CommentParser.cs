using Business.FlowScript.Catalogs;
using Business.FlowScript.Import.Lexing;

namespace Business.FlowScript.Import.Parsers.Structure
{
    internal sealed class CommentParser : BaseParser<string>
    {
        public CommentParser(IReadOnlyList<ScriptToken> tokens) : base(tokens)
        {
        }

        public override string Parse()
        {
            // # A fresh profile every time.
            ExpectKeyword(ScriptSymbolEnum.COMMENT);
            string comment = ExtractText();
            ExpectEnd();

            return comment;
        }
    }
}
