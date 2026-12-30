using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class BreakWriterTests
    {
        // A step moved out from under what it broke out of has nothing to leave, and the file keeps that.
        [Fact]
        public void A_break_names_the_step_it_leaves()
        {
            new BreakWriter(new FlowStep { FlowStepReference = new FlowStep { Name = "Retry" } }).Write().ShouldBe("Break           out of <[ Retry ]>");
            new BreakWriter(new FlowStep()).Write().ShouldBe("Break           out of <[  ]>");
        }
    }
}
