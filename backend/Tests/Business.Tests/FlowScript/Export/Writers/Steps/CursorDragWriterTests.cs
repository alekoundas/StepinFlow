using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class CursorDragWriterTests
    {
        [Fact]
        public void A_drag_says_where_it_starts_and_where_it_ends()
        {
            FlowStep step = new FlowStep { FlowPoint = new FlowPoint { Name = "Hamburger" }, FlowStepReferenceEnd = new FlowStep { Name = "Find the cart" } };
            new CursorDragWriter(step).Write().ShouldBe("Drag            at point <[ Hamburger ]> to <[ Find the cart ]>");

            FlowStep back = new FlowStep { FlowStepReference = new FlowStep { Name = "Find the cart" }, FlowPointEnd = new FlowPoint { Name = "Hamburger" } };
            new CursorDragWriter(back).Write().ShouldBe("Drag            at <[ Find the cart ]> to point <[ Hamburger ]>");
        }

        [Fact]
        public void A_drag_with_neither_leaves_both_quotes_empty()
        {
            new CursorDragWriter(new FlowStep()).Write().ShouldBe("Drag            at <[  ]> to <[  ]>");
        }
    }
}
