using Business.FlowScript.Diagnostics;
using Business.FlowScript.Import.Parsers.Header;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Header
{
    public sealed class AreaParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowArea Read(string line)
        {
            return new AreaParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        // ================================================================
        // A window or a tab
        // ================================================================

        [Fact]
        public void A_window_is_found_by_its_program()
        {
            Read("<[ Shop ]> window process <[ chrome.exe ]>").ShouldBeEquivalentTo(new FlowArea { Name = "Shop", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "chrome.exe" });
        }

        [Theory]
        [InlineData("is", TitleMatchModeEnum.EQUALS)]
        [InlineData("contains", TitleMatchModeEnum.CONTAINS)]
        [InlineData("starts with", TitleMatchModeEnum.STARTS_WITH)]
        [InlineData("matches", TitleMatchModeEnum.REGEX)]
        public void A_window_can_be_told_apart_by_its_title(string word, TitleMatchModeEnum mode)
        {
            Read($"<[ Shop ]> window process <[ chrome.exe ]> title {word} <[ Swag Labs ]>").ShouldBeEquivalentTo(new FlowArea { Name = "Shop", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "chrome.exe", TitleMatchMode = mode, TitlePattern = "Swag Labs" });
        }

        [Fact]
        public void A_window_takes_its_frame_only_when_the_line_says_so()
        {
            Read("<[ Shop ]> window process <[ chrome.exe ]> with frame").ShouldBeEquivalentTo(new FlowArea { Name = "Shop", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "chrome.exe", IgnoreWindowBorders = false });
        }

        // By its address alone: a browser's title is its front tab's.
        [Fact]
        public void A_tab_is_found_by_its_address_in_its_browser()
        {
            Read("<[ Cart ]> window process <[ chrome.exe ]> tab <[ shop.example.com/cart ]>").ShouldBeEquivalentTo(new FlowArea { Name = "Cart", Type = FlowAreaTypeEnum.BROWSER_TAB, ProcessName = "chrome.exe", TabAddress = "shop.example.com/cart" });
        }

        [Theory]
        [InlineData("window process <[ chrome.exe ]> started by <[ chrome.exe --new-window ]>")]
        [InlineData("window process <[ chrome.exe ]> tab <[ shop.example.com ]> started by <[ chrome.exe --new-window ]>")]
        public void A_window_and_a_tab_say_what_starts_them(string line)
        {
            Read("<[ Shop ]> " + line).LaunchCommand.ShouldBe("chrome.exe --new-window");
        }

        [Fact]
        public void Every_clause_of_a_window_is_read_in_the_order_it_is_written()
        {
            FlowArea area = Read("<[ Game ]> main window process <[ game.exe ]> title is <[ My game ]> with frame started by <[ steam://rungameid/1 ]> scales with area 21:9 at 120dpi");

            area.ShouldBeEquivalentTo(new FlowArea
            {
                Name = "Game",
                IsMain = true,
                Type = FlowAreaTypeEnum.APPLICATION,
                ProcessName = "game.exe",
                TitleMatchMode = TitleMatchModeEnum.EQUALS,
                TitlePattern = "My game",
                IgnoreWindowBorders = false,
                LaunchCommand = "steam://rungameid/1",
                ScalesWith = ScalesWithEnum.AREA,
                AspectRatioWidth = 21,
                AspectRatioHeight = 9,
                AuthoredDpi = 120,
            });
        }

        // ================================================================
        // A monitor, a part of the screen, a part of another area
        // ================================================================

        // A device is quoted, so one called primary is not the primary monitor.
        [Theory]
        [InlineData("monitor primary", "")]
        [InlineData(@"monitor <[ \\.\DISPLAY2 ]>", @"\\.\DISPLAY2")]
        [InlineData("monitor <[ primary ]>", "primary")]
        public void A_monitor_is_the_primary_one_or_the_device_named(string line, string device)
        {
            Read("<[ Screen ]> " + line).ShouldBeEquivalentTo(new FlowArea { Name = "Screen", Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = device });
        }

        [Fact]
        public void A_part_of_the_screen_is_placed_in_pixels()
        {
            Read("<[ Box ]> on screen offset -10 20 size 300 200").ShouldBeEquivalentTo(new FlowArea { Name = "Box", Type = FlowAreaTypeEnum.CUSTOM, SizingMode = AreaSizingModeEnum.ABSOLUTE_PX, LocationX = -10, LocationY = 20, Width = 300, Height = 200 });
        }

        [Fact]
        public void A_part_of_an_area_is_placed_in_pixels_or_as_a_share_of_it()
        {
            Read("<[ Box ]> inside <[ Browser ]> offset 1 2 size 3 4").ShouldBeEquivalentTo(new FlowArea { Name = "Box", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowArea = _above.Browser, SizingMode = AreaSizingModeEnum.ABSOLUTE_PX, LocationX = 1, LocationY = 2, Width = 3, Height = 4 });
            Read("<[ Box ]> inside <[ Browser ]> ratio 0.1 0.25 size 0.5 0.75").ShouldBeEquivalentTo(new FlowArea { Name = "Box", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowArea = _above.Browser, SizingMode = AreaSizingModeEnum.RATIO, RatioX = 0.1f, RatioY = 0.25f, RatioWidth = 0.5f, RatioHeight = 0.75f });
        }

        // Reported at the name, and the rest of the line is still read.
        [Theory]
        [InlineData("Nowhere", DiagnosticCodeEnum.NAME_UNKNOWN)]
        [InlineData("Cart badge", DiagnosticCodeEnum.AREA_TOO_DEEP)]
        [InlineData("Origin", DiagnosticCodeEnum.NAME_UNKNOWN)]
        public void An_area_sits_only_in_one_above_it_that_sits_in_none(string parent, DiagnosticCodeEnum code)
        {
            FlowArea area = Read($"<[ Box ]> inside <[ {parent} ]> offset 1 2 size 3 4");

            (area.ParentFlowArea, area.Height).ShouldBe((null, 4));
            Diagnostic diagnostic = _above.Diagnostics.ShouldHaveSingleItem();
            (diagnostic.Code, diagnostic.Column).ShouldBe((code, 21));
        }

        // ================================================================
        // The words for any of them
        // ================================================================

        [Theory]
        [InlineData("window process <[ chrome.exe ]>")]
        [InlineData("window process <[ chrome.exe ]> tab <[ shop.example.com ]>")]
        [InlineData("monitor primary")]
        [InlineData("on screen offset 1 2 size 3 4")]
        public void Any_area_but_a_part_of_another_can_be_the_main_one(string line)
        {
            Read("<[ Shop ]> main " + line).IsMain.ShouldBeTrue();
            Read("<[ Shop ]> " + line).IsMain.ShouldBeFalse();
        }

        [Theory]
        [InlineData("scales with dpi", ScalesWithEnum.DPI, 16, 9, 0)]
        [InlineData("scales with area 16:9", ScalesWithEnum.AREA, 16, 9, 0)]
        [InlineData("scales with area 9:16", ScalesWithEnum.AREA, 9, 16, 0)]
        [InlineData("at 96dpi", null, 16, 9, 96)]
        [InlineData("scales with dpi at 144dpi", ScalesWithEnum.DPI, 16, 9, 144)]
        public void An_area_says_what_it_scales_with_and_the_DPI_it_was_made_at(string words, ScalesWithEnum? scalesWith, int aspectRatioWidth, int aspectRatioHeight, int dpi)
        {
            Read("<[ Screen ]> monitor primary " + words).ShouldBeEquivalentTo(new FlowArea { Name = "Screen", Type = FlowAreaTypeEnum.MONITOR, ScalesWith = scalesWith, AspectRatioWidth = aspectRatioWidth, AspectRatioHeight = aspectRatioHeight, AuthoredDpi = dpi });
        }

        [Theory]
        [InlineData("Shop window process <[ chrome.exe ]>", 1, """Unexpected "Shop", expected "<[".""")]
        [InlineData("<[ A ]>", 8, """Unexpected end of the line, expected "main", "window", "monitor", "on screen" or "inside".""")]
        [InlineData("<[ A ]> floating", 9, """Unexpected "floating", expected "main", "window", "monitor", "on screen" or "inside".""")]
        [InlineData("<[ A ]> main inside <[ Browser ]> offset 1 2 size 3 4", 14, """Unexpected "inside", expected "window", "monitor" or "on screen".""")]
        [InlineData("<[ A ]> window chrome", 16, """Unexpected "chrome", expected "process".""")]
        [InlineData("<[ A ]> window process chrome", 24, """Unexpected "chrome", expected "<[".""")]
        [InlineData("<[ A ]> window process <[ x ]> sideways", 32, """Unexpected "sideways", expected "tab", "title", "with frame", "started by", "scales with", "at" or the end of the line.""")]
        [InlineData("<[ A ]> window process <[ x ]> title resembles <[ y ]>", 38, """Unexpected "resembles", expected "starts with", "contains", "matches" or "is".""")]
        [InlineData("<[ A ]> window process <[ x ]> title is y", 41, """Unexpected "y", expected "<[".""")]
        [InlineData("<[ A ]> window process <[ x ]> title is <[ y ]> tab <[ z ]>", 49, """Unexpected "tab", expected "with frame", "started by", "scales with", "at" or the end of the line.""")]
        [InlineData("<[ A ]> window process <[ x ]> tab title is <[ y ]>", 36, """Unexpected "title", expected "<[".""")]
        [InlineData("<[ A ]> window process <[ x ]> tab <[ z ]> with frame", 44, """Unexpected "with frame", expected "started by", "scales with", "at" or the end of the line.""")]
        [InlineData("<[ A ]> window process <[ x ]> started by x", 43, """Unexpected "x", expected "<[".""")]
        [InlineData("<[ A ]> monitor", 16, """Unexpected end of the line, expected "primary" or "<[".""")]
        [InlineData("<[ A ]> monitor primary sideways", 25, """Unexpected "sideways", expected "scales with", "at" or the end of the line.""")]
        [InlineData("<[ A ]> on screen 1 2", 19, """Unexpected "1", expected "ratio" or "offset".""")]
        [InlineData("<[ A ]> on screen offset 0.5 2 size 3 4", 26, """Unexpected "0.5", expected a whole number.""")]
        [InlineData("<[ A ]> on screen offset 1 2 3 4", 30, """Unexpected "3", expected "size".""")]
        [InlineData("<[ A ]> on screen offset 1 2 size 3", 36, "Unexpected end of the line, expected a whole number.")]
        [InlineData("<[ A ]> on screen ratio 1 wide", 27, """Unexpected "wide", expected a number.""")]
        [InlineData("<[ A ]> on screen ratio 0 0 1 1", 29, """Unexpected "1", expected "size".""")]
        [InlineData("<[ A ]> on screen ratio 0 0 size 1", 35, "Unexpected end of the line, expected a number.")]
        [InlineData("<[ A ]> inside Browser", 16, """Unexpected "Browser", expected "<[".""")]
        [InlineData("<[ A ]> inside <[ Browser ]>", 29, """Unexpected end of the line, expected "ratio" or "offset".""")]
        [InlineData("<[ A ]> monitor primary scales with size", 37, """Unexpected "size", expected "dpi" or "area".""")]
        [InlineData("<[ A ]> monitor primary scales with area", 41, """Unexpected end of the line, expected an aspect ratio such as "16:9".""")]
        [InlineData("<[ A ]> monitor primary at 96", 28, """Unexpected "96", expected a number ending in "dpi".""")]
        [InlineData("<[ A ]> monitor primary at 96dpi scales with dpi", 34, """Unexpected "scales with", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
