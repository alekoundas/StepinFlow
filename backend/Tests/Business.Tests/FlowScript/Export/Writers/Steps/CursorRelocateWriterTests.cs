using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class CursorRelocateWriterTests
    {
        [Fact]
        public void A_move_says_where_it_goes()
        {
            new CursorRelocateWriter(new FlowStep { FlowPoint = new FlowPoint { Name = "Origin" } }).Write().ShouldBe("Move            to point <[ Origin ]>");
            new CursorRelocateWriter(new FlowStep { FlowStepReference = new FlowStep { Name = "Find the cart" } }).Write().ShouldBe("Move            to <[ Find the cart ]>");
            new CursorRelocateWriter(new FlowStep()).Write().ShouldBe("Move            to <[  ]>");
        }
    }
}
