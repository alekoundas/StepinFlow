using Business.FlowScript.Diagnostics;
using Business.FlowScript.Import.Parsers.Header;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Header
{
    public sealed class PointParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowPoint Read(string line)
        {
            return new PointParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("<[ Corner ]> on screen offset 12 -12", 0)]
        [InlineData("<[ Corner ]> on screen offset 12 -12 at 120dpi", 120)]
        public void A_point_on_the_screen_is_so_many_pixels_from_its_corner(string line, int dpi)
        {
            Read(line).ShouldBeEquivalentTo(new FlowPoint { Name = "Corner", OffsetMode = AreaSizingModeEnum.ABSOLUTE_PX, LocationX = 12, LocationY = -12, AuthoredDpi = dpi });
        }

        // A point can sit in any area, one inside another included.
        [Fact]
        public void A_point_in_an_area_is_pixels_from_its_corner_or_a_share_of_it()
        {
            Read("<[ Menu ]> inside <[ Browser ]> offset 40 8 at 96dpi").ShouldBeEquivalentTo(new FlowPoint { Name = "Menu", FlowArea = _above.Browser, OffsetMode = AreaSizingModeEnum.ABSOLUTE_PX, LocationX = 40, LocationY = 8, AuthoredDpi = 96 });
            Read("<[ Menu ]> inside <[ Cart badge ]> ratio 0.95 0.05").ShouldBeEquivalentTo(new FlowPoint { Name = "Menu", FlowArea = _above.Badge, OffsetMode = AreaSizingModeEnum.RATIO, RatioX = 0.95f, RatioY = 0.05f });
            _above.Diagnostics.ShouldBeEmpty();
        }

        [Fact]
        public void A_point_in_an_area_nothing_above_declares_is_reported_at_the_name_and_still_read()
        {
            FlowPoint point = Read("<[ Menu ]> inside <[ Nowhere ]> offset 40 8");

            (point.FlowArea, point.LocationY).ShouldBe((null, 8));
            Diagnostic diagnostic = _above.Diagnostics.ShouldHaveSingleItem();
            (diagnostic.Code, diagnostic.Column).ShouldBe((DiagnosticCodeEnum.NAME_UNKNOWN, 22));
        }

        [Theory]
        [InlineData("Menu on screen offset 1 2", 1, """Unexpected "Menu", expected "<[".""")]
        [InlineData("<[ Menu ]> offset 1 2", 12, """Unexpected "offset", expected "inside" or "on screen".""")]
        [InlineData("<[ Menu ]> inside Browser", 19, """Unexpected "Browser", expected "<[".""")]
        [InlineData("<[ Menu ]> on screen 1 2", 22, """Unexpected "1", expected "ratio" or "offset".""")]
        [InlineData("<[ Menu ]> on screen ratio 0.5", 31, "Unexpected end of the line, expected a number.")]
        [InlineData("<[ Menu ]> on screen offset 1", 30, "Unexpected end of the line, expected a whole number.")]
        [InlineData("<[ Menu ]> on screen offset 1 2 at nope", 36, """Unexpected "nope", expected a number ending in "dpi".""")]
        [InlineData("<[ Menu ]> on screen offset 1 2 offset 3 4", 33, """Unexpected "offset", expected "at" or the end of the line.""")]
        [InlineData("<[ Menu ]> on screen offset 1 2 at 96dpi now", 42, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
