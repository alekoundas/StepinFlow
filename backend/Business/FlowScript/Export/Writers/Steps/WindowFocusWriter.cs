using Core.Enums;
using Core.Models.Database;

namespace Business.FlowScript.Export.Writers.Steps
{
    internal sealed class WindowFocusWriter : BaseStepWriter
    {
        public WindowFocusWriter(FlowStep step) : base(step)
        {
        }

        protected override void Compose()
        {
            // Focus Window  <[ name ]>   <[ Browser ]>
            WriteKeyword(FlowStepTypeEnum.WINDOW_FOCUS);
            WriteGapUntil(KEYWORD_GAP_UNTIL);
            WriteQuote(Step.Name);

            WriteGap();
            WriteQuote(Step.FlowArea?.Name);

        }
    }
}
