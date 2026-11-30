using Business.FlowScript.Catalogs;
using Core.Enums;
using Core.Models.Database;

namespace Business.FlowScript.Export.Writers.Steps
{
    internal sealed class CursorRelocateWriter : BaseStepWriter
    {
        public CursorRelocateWriter(FlowStep step) : base(step)
        {
        }

        protected override void Compose()
        {
            // Move  to point <[ X ]> | to <[ step ]>
            WriteKeyword(FlowStepTypeEnum.CURSOR_RELOCATE);
            WriteGapUntil(KEYWORD_GAP_UNTIL);
            WriteKeyword(ScriptSymbolEnum.TO);
            WriteTarget(Step.FlowPoint, Step.FlowStepReference);
        }
    }
}
