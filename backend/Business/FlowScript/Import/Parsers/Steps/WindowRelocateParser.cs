using Business.FlowScript.Catalogs;
using Business.FlowScript.Import.Lexing;
using Core.Enums;
using Core.Models.Database;

namespace Business.FlowScript.Import.Parsers.Steps
{
    internal sealed class WindowRelocateParser : BaseStepParser
    {
        public WindowRelocateParser(IReadOnlyList<ScriptToken> tokens, ScriptScope scope) : base(tokens, scope)
        {
        }

        public override FlowStep Parse()
        {
            // Move Window  <[ name ]>   <[ Browser ]>   to point <[ X ]>
            ExpectKeyword(FlowStepTypeEnum.WINDOW_RELOCATE);
            FlowStep step = new FlowStep() { FlowStepType = FlowStepTypeEnum.WINDOW_RELOCATE };

            step.Name = ExtractName();
            step.FlowArea = ExtractWindowArea();

            ExpectKeyword(ScriptSymbolEnum.TO);
            (step.FlowPoint, step.FlowStepReference) = ExtractTarget();

            ExpectEnd();

            return step;
        }
    }
}
