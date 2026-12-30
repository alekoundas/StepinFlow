using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class WindowFocusWriterTests
    {
        [Fact]
        public void A_focus_names_itself_then_its_window()
        {
            new WindowFocusWriter(new FlowStep { Name = "To the front", FlowArea = new FlowArea { Name = "Browser" } }).Write().ShouldBe("Focus Window    <[ To the front ]>   <[ Browser ]>");
            new WindowFocusWriter(new FlowStep { Name = "To the front" }).Write().ShouldBe("Focus Window    <[ To the front ]>   <[  ]>");
        }
    }
}
