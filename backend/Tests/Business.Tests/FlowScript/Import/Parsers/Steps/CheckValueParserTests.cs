using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class CheckValueParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new CheckValueParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void A_check_reads_the_step_its_variable_names()
        {
            FlowStep step = Read("Check Value <[ Large ]> <[ {{Read the total}} ]> > <[ 100 ]>");

            step.ShouldBeEquivalentTo(new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.CHECK_VALUE,
                Name = "Large",
                FlowStepReference = _above.Total,
                ConditionType = ConditionTypeEnum.GREATER_THAN,
                ConditionText = "100",
            });
        }

        [Fact]
        public void A_check_saved_with_nothing_picked_reads_nothing()
        {
            FlowStep step = Read("Check Value <[ Large ]> <[  ]> is empty");

            step.ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.CHECK_VALUE, Name = "Large", ConditionType = ConditionTypeEnum.IS_EMPTY });
        }

        // An input is {{name}} too, but a check reads a step.
        [Fact]
        public void A_variable_no_step_is_called_is_reported_at_it_and_the_rest_is_still_read()
        {
            FlowStep step = Read("Check Value <[ Large ]> <[ {{username}} ]> is <[ x ]>");

            (step.FlowStepReference, step.ConditionText).ShouldBe((null, "x"));
            _above.Diagnostics.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
                x => x.Code.ShouldBe(DiagnosticCodeEnum.NAME_UNKNOWN),
                x => x.Column.ShouldBe(28),
                x => x.Message.ShouldContain("\"username\""));
        }

        [Theory]
        [InlineData("Check Text <[ Large ]>", 1, """Unexpected "Check Text", expected "Check Value".""")]
        [InlineData("Check Value", 12, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Check Value <[ Large ]>", 24, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Check Value <[ Large ]> <[ Read the total ]> is empty", 28, """Unexpected "Read the total", expected a name in {{ }}.""")]
        [InlineData("Check Value <[ Large ]> <[ x ]> is empty", 28, """Unexpected "x", expected a name in {{ }}.""")]
        [InlineData("Check Value <[ Large ]> <[ {{Read the total ]> is empty", 28, """Unexpected "{{Read the total", expected a name in {{ }}.""")]
        [InlineData("Check Value <[ Large ]> <[ Read the total}} ]> is empty", 28, """Unexpected "Read the total}}", expected a name in {{ }}.""")]
        [InlineData("Check Value <[ Large ]> <[  ]>", 31, """Unexpected end of the line, expected "is not empty", "is empty", "is not", "is", "does not contain", "contains", "matches", "between", ">", "<", "has length", "longer than" or "shorter than".""")]
        [InlineData("Check Value <[ Large ]> <[  ]> > 100", 34, """Unexpected "100", expected "<[".""")]
        [InlineData("Check Value <[ Large ]> <[  ]> is empty now", 41, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
