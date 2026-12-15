using Core.Enums;
using Core.Models.Database;

namespace Business.FlowScript.Export.Writers.Steps
{
    internal sealed class SystemActionWriter : BaseStepWriter
    {
        public SystemActionWriter(FlowStep step) : base(step)
        {
        }

        protected override void Compose()
        {
            // System  LOCK_WORKSTATION | System  SHUTDOWN_IN 60000ms
            WriteKeyword(FlowStepTypeEnum.SYSTEM_ACTION);
            WriteGapUntil(KEYWORD_GAP_UNTIL);
            WriteKeyword(Step.SystemActionType);

            if (Step.SystemActionType == SystemActionTypeEnum.SHUTDOWN_IN)
                WriteMilliseconds(Step.WaitForMilliseconds);
        }
    }
}
