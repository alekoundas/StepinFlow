using Business.FlowScript.Export.Writers.Header;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Header
{
    public sealed class PointWriterTests
    {
        [Fact]
        public void A_point_is_on_the_screen_or_inside_an_area()
        {
            new PointWriter(new FlowPoint { Name = "Menu", OffsetMode = AreaSizingModeEnum.ABSOLUTE_PX, LocationX = 12, LocationY = -12 }).Write().ShouldBe("<[ Menu ]>          on screen   offset 12 -12");
            new PointWriter(new FlowPoint { Name = "Menu", FlowArea = new FlowArea { Name = "Browser" }, OffsetMode = AreaSizingModeEnum.RATIO, RatioX = 0.5f, RatioY = 1f }).Write().ShouldBe("<[ Menu ]>          inside <[ Browser ]>   ratio 0.50 1.00");
        }

        [Theory]
        [InlineData(120, "   at 120dpi")]
        [InlineData(1, "   at 1dpi")]
        [InlineData(0, "")]
        public void The_DPI_it_was_captured_at_stands_last(int dpi, string text)
        {
            new PointWriter(new FlowPoint { Name = "Menu", OffsetMode = AreaSizingModeEnum.ABSOLUTE_PX, LocationX = 40, LocationY = 8, AuthoredDpi = dpi }).Write().ShouldBe("<[ Menu ]>          on screen   offset 40 8" + text);
        }
    }
}
