using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class BranchParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new BranchParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("Success:", FlowStepTypeEnum.SUCCESS)]
        [InlineData("Failure:", FlowStepTypeEnum.FAILURE)]
        public void A_branch_is_its_word_alone(string line, FlowStepTypeEnum type)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = type });
        }

        [Theory]
        [InlineData("Wait", 1, """Unexpected "Wait", expected "Success:" or "Failure:".""")]
        [InlineData("Success: now", 10, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
