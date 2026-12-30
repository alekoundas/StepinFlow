using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class WindowCloseWriterTests
    {
        // Zero is the five seconds a close waits unless told otherwise.
        [Theory]
        [InlineData(0, false, "Close Window    <[ Leave ]>   <[ Notepad ]>")]
        [InlineData(10000, false, "Close Window    <[ Leave ]>   <[ Notepad ]>   timeout 10000ms")]
        [InlineData(0, true, "Close Window    <[ Leave ]>   <[ Notepad ]>   then force")]
        [InlineData(10000, true, "Close Window    <[ Leave ]>   <[ Notepad ]>   timeout 10000ms   then force")]
        public void A_close_names_its_window_how_long_it_waits_and_whether_it_forces(int timeout, bool isForced, string line)
        {
            FlowStep step = new FlowStep { Name = "Leave", FlowArea = new FlowArea { Name = "Notepad" }, TimeoutMilliseconds = timeout, IsCloseForced = isForced };

            new WindowCloseWriter(step).Write().ShouldBe(line);
        }

        [Fact]
        public void A_close_without_a_window_leaves_that_quote_empty()
        {
            new WindowCloseWriter(new FlowStep { Name = "Leave" }).Write().ShouldBe("Close Window    <[ Leave ]>   <[  ]>");
        }
    }
}
