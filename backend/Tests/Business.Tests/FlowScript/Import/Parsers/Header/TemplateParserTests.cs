using Business.FlowScript.Import.Parsers.Header;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Header
{
    public sealed class TemplateParserTests
    {
        private static FlowTemplate Read(string line)
        {
            return new TemplateParser(TestLine.Tokens(line)).Parse();
        }

        // Where it is clicked can lie outside the picture.
        [Theory]
        [InlineData("<[ a.png ]> click 60 12", 60, 12, 0, 0, 0)]
        [InlineData("<[ a.png ]> click -4 30", -4, 30, 0, 0, 0)]
        [InlineData("<[ a.png ]> click 0 0 captured 1920x1080", 0, 0, 1920, 1080, 0)]
        [InlineData("<[ a.png ]> click 0 0 at 96dpi", 0, 0, 0, 0, 96)]
        [InlineData("<[ a.png ]> click 0 0 captured 1920x1080 at 120dpi", 0, 0, 1920, 1080, 120)]
        public void A_template_says_where_it_is_clicked_and_what_it_was_cut_from(string line, int x, int y, int width, int height, int dpi)
        {
            Read(line).ShouldBeEquivalentTo(new FlowTemplate { Name = "a.png", ClickOffsetX = x, ClickOffsetY = y, AuthoredFlowAreaWidth = width, AuthoredFlowAreaHeight = height, AuthoredDpi = dpi });
        }

        [Theory]
        [InlineData("a.png click 1 2", 1, """Unexpected "a.png", expected "<[".""")]
        [InlineData("<[ a.png ]> captured 8x6", 13, """Unexpected "captured", expected "click".""")]
        [InlineData("<[ a.png ]> click here", 19, """Unexpected "here", expected a whole number.""")]
        [InlineData("<[ a.png ]> click 1", 20, "Unexpected end of the line, expected a whole number.")]
        [InlineData("<[ a.png ]> click 1 2 large", 23, """Unexpected "large", expected "captured", "at" or the end of the line.""")]
        [InlineData("<[ a.png ]> click 1 2 captured 800", 32, """Unexpected "800", expected a width and a height joined by "x".""")]
        [InlineData("<[ a.png ]> click 1 2 captured 8x6 now", 36, """Unexpected "now", expected "at" or the end of the line.""")]
        [InlineData("<[ a.png ]> click 1 2 at soon", 26, """Unexpected "soon", expected a number ending in "dpi".""")]
        [InlineData("<[ a.png ]> click 1 2 at 96dpi captured 8x6", 32, """Unexpected "captured", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
