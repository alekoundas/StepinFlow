using Business.FlowScript.Catalogs;
using Business.FlowScript.Import.Lexing;
using Core.Enums;
using Core.Models.Database;

namespace Business.FlowScript.Import.Parsers.Steps
{
    internal sealed class WindowResizeParser : BaseStepParser
    {
        public WindowResizeParser(IReadOnlyList<ScriptToken> tokens, ScriptScope scope) : base(tokens, scope)
        {
        }

        public override FlowStep Parse()
        {
            // Resize Window  <[ name ]>   <[ Browser ]>   size 1280 720
            ExpectKeyword(FlowStepTypeEnum.WINDOW_RESIZE);
            FlowStep step = new FlowStep() { FlowStepType = FlowStepTypeEnum.WINDOW_RESIZE };

            step.Name = ExtractName();
            step.FlowArea = ExtractWindowArea();

            ExpectKeyword(ScriptSymbolEnum.SIZE);
            step.WindowWidth = ExtractInteger();
            step.WindowHeight = ExtractInteger();

            ExpectEnd();

            return step;
        }
    }
}
