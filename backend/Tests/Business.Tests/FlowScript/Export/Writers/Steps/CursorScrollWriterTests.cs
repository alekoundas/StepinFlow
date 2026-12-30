using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class CursorScrollWriterTests
    {
        // No direction goes down, which is what a scroll did before there was one.
        [Theory]
        [InlineData(CursorScrollDirectionTypeEnum.UP, 1, "Scroll          up 1")]
        [InlineData(CursorScrollDirectionTypeEnum.DOWN, 3, "Scroll          down 3")]
        [InlineData(CursorScrollDirectionTypeEnum.LEFT, 5, "Scroll          left 5")]
        [InlineData(CursorScrollDirectionTypeEnum.RIGHT, 12, "Scroll          right 12")]
        [InlineData(null, 3, "Scroll          down 3")]
        public void A_scroll_says_which_way_and_how_many_notches(CursorScrollDirectionTypeEnum? direction, int notches, string line)
        {
            new CursorScrollWriter(new FlowStep { CursorScrollDirectionType = direction, LoopCount = notches }).Write().ShouldBe(line);
        }
    }
}
