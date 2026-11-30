using Business.FlowScript.Import.Lexing;
using Core.Enums;
using Core.Models.Database;

namespace Business.FlowScript.Import.Parsers.Steps
{
    internal sealed class CursorScrollParser : BaseStepParser
    {
        public CursorScrollParser(IReadOnlyList<ScriptToken> tokens, ScriptScope scope) : base(tokens, scope)
        {
        }

        public override FlowStep Parse()
        {
            // Scroll  down 3
            ExpectKeyword(FlowStepTypeEnum.CURSOR_SCROLL);
            FlowStep step = new FlowStep() { FlowStepType = FlowStepTypeEnum.CURSOR_SCROLL };

            step.CursorScrollDirectionType = ExtractKeyword<CursorScrollDirectionTypeEnum>();
            step.LoopCount = ExtractInteger();

            ExpectEnd();

            return step;
        }
    }
}
