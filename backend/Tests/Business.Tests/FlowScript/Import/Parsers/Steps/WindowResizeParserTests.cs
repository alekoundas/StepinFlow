using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class WindowResizeParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new WindowResizeParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void A_window_gets_the_width_and_then_the_height_its_line_gives()
        {
            Read("Resize Window <[ Size ]> <[ Browser ]> size 1280 720").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_RESIZE, Name = "Size", FlowArea = _above.Browser, WindowWidth = 1280, WindowHeight = 720 });
        }

        [Fact]
        public void A_resize_saved_with_no_window_has_none()
        {
            Read("Resize Window <[ Size ]> <[  ]> size 0 0").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_RESIZE, Name = "Size" });
        }

        [Theory]
        [InlineData("Move Window <[ Size ]> <[ Browser ]>", 1, """Unexpected "Move Window", expected "Resize Window".""")]
        [InlineData("Resize Window <[ Size ]> <[ Browser ]>", 39, """Unexpected end of the line, expected "size".""")]
        [InlineData("Resize Window <[ Size ]> <[ Browser ]> size 1280x720", 45, """Unexpected "1280x720", expected a whole number.""")]
        [InlineData("Resize Window <[ Size ]> <[ Browser ]> size 1280", 49, "Unexpected end of the line, expected a whole number.")]
        [InlineData("Resize Window <[ Size ]> <[ Browser ]> size 1280 720 now", 54, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
