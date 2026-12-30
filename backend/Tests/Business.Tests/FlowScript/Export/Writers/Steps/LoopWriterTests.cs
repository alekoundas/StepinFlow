using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class LoopWriterTests
    {
        [Theory]
        [InlineData(5, false, "Loop            <[ Retry ]>   5 times")]
        [InlineData(1, false, "Loop            <[ Retry ]>   1 times")]
        [InlineData(5, true, "Loop            <[ Retry ]>   forever")]
        public void A_loop_says_how_often_or_that_it_never_ends(int count, bool isInfinite, string line)
        {
            new LoopWriter(new FlowStep { Name = "Retry", LoopCount = count, IsLoopInfinite = isInfinite }).Write().ShouldBe(line);
        }
    }
}
