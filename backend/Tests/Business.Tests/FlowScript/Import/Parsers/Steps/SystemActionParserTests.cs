using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class SystemActionParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new SystemActionParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        // Only a shutdown says how long until then.
        [Theory]
        [InlineData("System LOCK_WORKSTATION", SystemActionTypeEnum.LOCK_WORKSTATION, 0)]
        [InlineData("System SLEEP_PC", SystemActionTypeEnum.SLEEP_PC, 0)]
        [InlineData("System CANCEL_SHUTDOWN", SystemActionTypeEnum.CANCEL_SHUTDOWN, 0)]
        [InlineData("System SHUTDOWN_IN 60000ms", SystemActionTypeEnum.SHUTDOWN_IN, 60000)]
        [InlineData("System SHUTDOWN_IN 0ms", SystemActionTypeEnum.SHUTDOWN_IN, 0)]
        public void An_action_is_its_word(string line, SystemActionTypeEnum action, int milliseconds)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_ACTION, SystemActionType = action, WaitForMilliseconds = milliseconds });
        }

        [Theory]
        [InlineData("Shell SLEEP_PC", 1, """Unexpected "Shell", expected "System".""")]
        [InlineData("System", 7, """Unexpected end of the line, expected "LOCK_WORKSTATION", "SLEEP_PC", "SHUTDOWN_IN" or "CANCEL_SHUTDOWN".""")]
        [InlineData("System sleep_pc", 8, """Unexpected "sleep_pc", expected "LOCK_WORKSTATION", "SLEEP_PC", "SHUTDOWN_IN" or "CANCEL_SHUTDOWN".""")]
        [InlineData("System 1", 8, """Unexpected "1", expected "LOCK_WORKSTATION", "SLEEP_PC", "SHUTDOWN_IN" or "CANCEL_SHUTDOWN".""")]
        [InlineData("System SHUTDOWN_IN", 19, """Unexpected end of the line, expected a number ending in "ms".""")]
        [InlineData("System SHUTDOWN_IN -5ms", 20, """Unexpected "-5ms", expected a number ending in "ms".""")]
        [InlineData("System SLEEP_PC 5ms", 17, """Unexpected "5ms", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
