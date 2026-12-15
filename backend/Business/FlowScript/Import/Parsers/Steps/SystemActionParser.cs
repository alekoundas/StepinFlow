using Business.FlowScript.Models;
using Core.Enums;
using Core.Models.Database;

namespace Business.FlowScript.Import.Parsers.Steps
{
    internal sealed class SystemActionParser : BaseStepParser
    {
        public SystemActionParser(IReadOnlyList<ScriptToken> tokens, ScriptScope scope) : base(tokens, scope)
        {
        }

        public override FlowStep Parse()
        {
            // System  LOCK_WORKSTATION | System  SHUTDOWN_IN 60000ms
            ExpectKeyword(FlowStepTypeEnum.SYSTEM_ACTION);
            FlowStep step = new FlowStep() { FlowStepType = FlowStepTypeEnum.SYSTEM_ACTION };

            step.SystemActionType = ExtractKeyword<SystemActionTypeEnum>();

            if (step.SystemActionType == SystemActionTypeEnum.SHUTDOWN_IN)
                step.WaitForMilliseconds = ExtractMilliseconds();

            ExpectEnd();

            return step;
        }
    }
}
