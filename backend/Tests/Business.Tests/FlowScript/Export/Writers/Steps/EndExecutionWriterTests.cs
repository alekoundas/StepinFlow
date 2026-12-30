using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class EndExecutionWriterTests
    {
        [Theory]
        [InlineData(true, "", "End Execution   passed")]
        [InlineData(false, "did not reach the products page", "End Execution   failed  <[ did not reach the products page ]>")]
        [InlineData(false, "", "End Execution   failed  <[  ]>")]
        public void An_end_says_whether_the_execution_passed_and_why_not(bool isPassed, string message, string line)
        {
            new EndExecutionWriter(new FlowStep { EndExecutionAsSuccess = isPassed, Message = message }).Write().ShouldBe(line);
        }
    }
}
