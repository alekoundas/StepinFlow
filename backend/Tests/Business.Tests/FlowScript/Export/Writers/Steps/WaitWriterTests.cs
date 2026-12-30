using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class WaitWriterTests
    {
        [Theory]
        [InlineData(800, 0, "Wait            800ms")]
        [InlineData(800, 800, "Wait            800ms")]
        [InlineData(800, 801, "Wait            800ms to 801ms")]
        [InlineData(0, 0, "Wait            0ms")]
        public void A_wait_is_one_time_or_a_range(int from, int to, string line)
        {
            new WaitWriter(new FlowStep { WaitForMilliseconds = from, WaitForMillisecondsMax = to }).Write().ShouldBe(line);
        }
    }
}
