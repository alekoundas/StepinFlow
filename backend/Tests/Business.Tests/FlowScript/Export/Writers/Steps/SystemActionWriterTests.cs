using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class SystemActionWriterTests
    {
        // The wait is a column every step has, and only a shutdown reads it.
        [Theory]
        [InlineData(SystemActionTypeEnum.LOCK_WORKSTATION, "System          LOCK_WORKSTATION")]
        [InlineData(SystemActionTypeEnum.SLEEP_PC, "System          SLEEP_PC")]
        [InlineData(SystemActionTypeEnum.SHUTDOWN_IN, "System          SHUTDOWN_IN 60000ms")]
        [InlineData(SystemActionTypeEnum.CANCEL_SHUTDOWN, "System          CANCEL_SHUTDOWN")]
        public void Only_a_shutdown_says_how_long_until_then(SystemActionTypeEnum action, string line)
        {
            new SystemActionWriter(new FlowStep { SystemActionType = action, WaitForMilliseconds = 60000 }).Write().ShouldBe(line);
        }
    }
}
