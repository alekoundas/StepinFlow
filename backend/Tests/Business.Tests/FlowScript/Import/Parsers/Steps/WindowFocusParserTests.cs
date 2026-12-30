using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class WindowFocusParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new WindowFocusParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void A_focus_brings_forward_the_window_it_names()
        {
            Read("Focus Window <[ Show ]> <[ Browser ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_FOCUS, Name = "Show", FlowArea = _above.Browser });
        }

        [Fact]
        public void A_focus_saved_with_no_window_has_none()
        {
            Read("Focus Window <[ Show ]> <[  ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_FOCUS, Name = "Show" });
        }

        [Theory]
        [InlineData("Close Window <[ Show ]> <[ Browser ]>", 1, """Unexpected "Close Window", expected "Focus Window".""")]
        [InlineData("Focus Window", 13, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Focus Window <[ Show ]>", 24, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Focus Window <[ Show ]> Browser", 25, """Unexpected "Browser", expected "<[".""")]
        [InlineData("Focus Window <[ Show ]> <[ Browser ]> now", 39, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
