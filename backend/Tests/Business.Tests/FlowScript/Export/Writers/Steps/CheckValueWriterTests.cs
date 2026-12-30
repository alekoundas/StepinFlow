using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class CheckValueWriterTests
    {
        [Fact]
        public void A_check_names_itself_then_the_step_it_reads_as_its_variable()
        {
            FlowStep step = new FlowStep
            {
                Name = "Order is large",
                FlowStepReference = new FlowStep { Name = "Read the total" },
                ConditionType = ConditionTypeEnum.GREATER_THAN,
                ConditionText = "100",
            };

            new CheckValueWriter(step).Write().ShouldBe("Check Value     <[ Order is large ]>   <[ {{Read the total}} ]> > <[ 100 ]>");
        }

        [Fact]
        public void A_check_that_reads_no_step_leaves_that_quote_empty()
        {
            FlowStep step = new FlowStep { Name = "Order is large", ConditionType = ConditionTypeEnum.IS_EMPTY };

            new CheckValueWriter(step).Write().ShouldBe("Check Value     <[ Order is large ]>   <[  ]> is empty");
        }
    }
}
