using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class WaitParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new WaitParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("Wait 800ms", 800, 0)]
        [InlineData("Wait 0ms", 0, 0)]
        [InlineData("Wait 800ms to 1200ms", 800, 1200)]
        public void A_wait_is_a_time_or_a_time_between_two(string line, int milliseconds, int upTo)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = milliseconds, WaitForMillisecondsMax = upTo });
        }

        [Theory]
        [InlineData("Loop 800ms", 1, """Unexpected "Loop", expected "Wait".""")]
        [InlineData("Wait", 5, """Unexpected end of the line, expected a number ending in "ms".""")]
        [InlineData("Wait soon", 6, """Unexpected "soon", expected a number ending in "ms".""")]
        [InlineData("Wait 800", 6, """Unexpected "800", expected a number ending in "ms".""")]
        [InlineData("Wait 800ms 1200ms", 12, """Unexpected "1200ms", expected "to" or the end of the line.""")]
        [InlineData("Wait 800ms to", 14, """Unexpected end of the line, expected a number ending in "ms".""")]
        [InlineData("Wait 800ms to 1200ms to 1300ms", 22, """Unexpected "to", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
