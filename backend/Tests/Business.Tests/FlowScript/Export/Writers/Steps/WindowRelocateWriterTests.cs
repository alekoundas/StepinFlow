using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class WindowRelocateWriterTests
    {
        [Fact]
        public void A_move_names_itself_its_window_and_the_point_it_goes_to()
        {
            FlowStep step = new FlowStep { Name = "Move it", FlowArea = new FlowArea { Name = "Browser" }, FlowPoint = new FlowPoint { Name = "Origin" } };

            new WindowRelocateWriter(step).Write().ShouldBe("Move Window     <[ Move it ]>   <[ Browser ]>   to point <[ Origin ]>");
        }

        [Fact]
        public void A_move_without_a_window_or_a_point_leaves_those_quotes_empty()
        {
            new WindowRelocateWriter(new FlowStep { Name = "Move it" }).Write().ShouldBe("Move Window     <[ Move it ]>   <[  ]>   to <[  ]>");
        }
    }
}
