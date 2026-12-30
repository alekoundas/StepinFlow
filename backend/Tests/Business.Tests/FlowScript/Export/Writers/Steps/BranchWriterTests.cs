using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class BranchWriterTests
    {
        [Theory]
        [InlineData(FlowStepTypeEnum.SUCCESS, "Success:")]
        [InlineData(FlowStepTypeEnum.FAILURE, "Failure:")]
        public void A_branch_is_its_word_alone(FlowStepTypeEnum type, string line)
        {
            new BranchWriter(new FlowStep { FlowStepType = type }).Write().ShouldBe(line);
        }
    }
}
