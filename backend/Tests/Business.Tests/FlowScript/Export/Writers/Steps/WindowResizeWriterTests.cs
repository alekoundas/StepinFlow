using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class WindowResizeWriterTests
    {
        [Fact]
        public void A_resize_names_itself_its_window_and_the_size()
        {
            FlowStep step = new FlowStep { Name = "Fit", FlowArea = new FlowArea { Name = "Browser" }, WindowWidth = 1280, WindowHeight = 720 };

            new WindowResizeWriter(step).Write().ShouldBe("Resize Window   <[ Fit ]>   <[ Browser ]>   size 1280 720");
        }

        [Fact]
        public void A_resize_without_a_window_leaves_that_quote_empty()
        {
            new WindowResizeWriter(new FlowStep { Name = "Fit" }).Write().ShouldBe("Resize Window   <[ Fit ]>   <[  ]>   size 0 0");
        }
    }
}
