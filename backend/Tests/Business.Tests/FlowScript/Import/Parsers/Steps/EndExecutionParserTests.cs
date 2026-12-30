using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class EndExecutionParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new EndExecutionParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void An_end_that_passed_is_the_word_alone()
        {
            Read("End Execution passed").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.END_EXECUTION, EndExecutionAsSuccess = true });
        }

        [Theory]
        [InlineData("End Execution failed <[ no username field ]>", "no username field")]
        [InlineData("End Execution failed <[  ]>", "")]
        public void An_end_that_failed_says_why(string line, string reason)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.END_EXECUTION, EndExecutionAsSuccess = false, Message = reason });
        }

        [Theory]
        [InlineData("Break passed", 1, """Unexpected "Break", expected "End Execution".""")]
        [InlineData("End Execution", 14, """Unexpected end of the line, expected "passed" or "failed".""")]
        [InlineData("End Execution passed <[ done ]>", 22, """Unexpected "<[", expected the end of the line.""")]
        [InlineData("End Execution failed", 21, """Unexpected end of the line, expected "<[".""")]
        [InlineData("End Execution failed <[ done ]> now", 33, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
