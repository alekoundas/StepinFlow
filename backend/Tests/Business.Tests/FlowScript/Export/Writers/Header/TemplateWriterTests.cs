using Business.FlowScript.Export.Writers.Header;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Header
{
    public sealed class TemplateWriterTests
    {
        // Half a size is none.
        [Theory]
        [InlineData(0, 0, 0, "<[ login.png ]>             click -4 10")]
        [InlineData(1920, 1080, 0, "<[ login.png ]>             click -4 10   captured 1920x1080")]
        [InlineData(0, 0, 96, "<[ login.png ]>             click -4 10   at 96dpi")]
        [InlineData(1920, 1080, 120, "<[ login.png ]>             click -4 10   captured 1920x1080 at 120dpi")]
        [InlineData(1, 1, 1, "<[ login.png ]>             click -4 10   captured 1x1 at 1dpi")]
        [InlineData(1920, 0, 0, "<[ login.png ]>             click -4 10")]
        [InlineData(0, 1080, 0, "<[ login.png ]>             click -4 10")]
        public void A_template_says_where_it_is_clicked_and_what_it_was_captured_on(int width, int height, int dpi, string line)
        {
            FlowTemplate template = new FlowTemplate { Name = "login.png", ClickOffsetX = -4, ClickOffsetY = 10, AuthoredFlowAreaWidth = width, AuthoredFlowAreaHeight = height, AuthoredDpi = dpi };

            new TemplateWriter(template).Write().ShouldBe(line);
        }
    }
}
