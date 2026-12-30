using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class WindowCloseParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new WindowCloseParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("Close Window <[ Shut ]> <[ Browser ]>", 0, false)]
        [InlineData("Close Window <[ Shut ]> <[ Browser ]> timeout 10000ms", 10000, false)]
        [InlineData("Close Window <[ Shut ]> <[ Browser ]> then force", 0, true)]
        [InlineData("Close Window <[ Shut ]> <[ Browser ]> timeout 10000ms then force", 10000, true)]
        public void A_close_waits_as_long_as_it_says_and_forces_only_when_it_says(string line, int milliseconds, bool isForced)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_CLOSE, Name = "Shut", FlowArea = _above.Browser, TimeoutMilliseconds = milliseconds, IsCloseForced = isForced });
        }

        [Fact]
        public void A_close_saved_with_no_window_has_none()
        {
            Read("Close Window <[ Shut ]> <[  ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_CLOSE, Name = "Shut" });
        }

        [Theory]
        [InlineData("Focus Window <[ Shut ]> <[ Browser ]>", 1, """Unexpected "Focus Window", expected "Close Window".""")]
        [InlineData("Close Window <[ Shut ]>", 24, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Close Window <[ Shut ]> <[ Browser ]> force", 39, """Unexpected "force", expected "timeout", "then force" or the end of the line.""")]
        [InlineData("Close Window <[ Shut ]> <[ Browser ]> timeout soon", 47, """Unexpected "soon", expected a number ending in "ms".""")]
        [InlineData("Close Window <[ Shut ]> <[ Browser ]> then force timeout 5ms", 50, """Unexpected "timeout", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
