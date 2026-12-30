using Business.FlowScript.Export.Writers.Header;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Header
{
    public sealed class AreaWriterTests
    {
        // What the line says after the area's name.
        private static string Write(FlowArea area)
        {
            area.Name = "Shop";
            string line = new AreaWriter(area).Write();

            line.ShouldStartWith("<[ Shop ]>          ");
            return line["<[ Shop ]>          ".Length..];
        }

        // ================================================================
        // A window
        // ================================================================

        [Theory]
        [InlineData("", TitleMatchModeEnum.CONTAINS, "window process <[ chrome.exe ]>")]
        [InlineData("  ", TitleMatchModeEnum.CONTAINS, "window process <[ chrome.exe ]>")]
        [InlineData("Swag Labs", TitleMatchModeEnum.CONTAINS, "window process <[ chrome.exe ]> title contains <[ Swag Labs ]>")]
        [InlineData("Swag Labs", TitleMatchModeEnum.EQUALS, "window process <[ chrome.exe ]> title is <[ Swag Labs ]>")]
        [InlineData("Swag Labs", TitleMatchModeEnum.STARTS_WITH, "window process <[ chrome.exe ]> title starts with <[ Swag Labs ]>")]
        [InlineData("Swag Labs", TitleMatchModeEnum.REGEX, "window process <[ chrome.exe ]> title matches <[ Swag Labs ]>")]
        public void A_window_is_found_by_its_process_and_its_title_if_it_has_one(string title, TitleMatchModeEnum mode, string text)
        {
            Write(new FlowArea { Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "chrome.exe", TitlePattern = title, TitleMatchMode = mode }).ShouldBe(text);
        }

        // Without the words the area leaves out the title bar and borders, which is nearly always wanted.
        [Fact]
        public void A_window_says_when_its_frame_counts_and_what_starts_it()
        {
            Write(new FlowArea { Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "game.exe", IgnoreWindowBorders = false }).ShouldBe("window process <[ game.exe ]>   with frame");
            Write(new FlowArea { Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "game.exe", LaunchCommand = "steam://rungameid/1" }).ShouldBe("window process <[ game.exe ]>   started by <[ steam://rungameid/1 ]>");
            Write(new FlowArea { Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "game.exe", IgnoreWindowBorders = false, LaunchCommand = "g" }).ShouldBe("window process <[ game.exe ]>   with frame   started by <[ g ]>");
        }

        // A tab is found by its address. Its browser's title and frame are no part of it, even when the
        // area was a window before.
        [Fact]
        public void A_browser_tab_is_its_browser_and_its_address()
        {
            FlowArea tab = new FlowArea
            {
                Type = FlowAreaTypeEnum.BROWSER_TAB,
                ProcessName = "chrome.exe",
                TabAddress = "shop.example.com/cart",
                TitlePattern = "Swag Labs",
                IgnoreWindowBorders = false,
            };
            Write(tab).ShouldBe("window process <[ chrome.exe ]>   tab <[ shop.example.com/cart ]>");

            tab.LaunchCommand = "chrome.exe";
            Write(tab).ShouldBe("window process <[ chrome.exe ]>   tab <[ shop.example.com/cart ]>   started by <[ chrome.exe ]>");
        }

        // ================================================================
        // A monitor, a part of the screen, a part of another area
        // ================================================================

        [Theory]
        [InlineData("", "monitor primary")]
        [InlineData(@"\\.\DISPLAY2", @"monitor <[ \\.\DISPLAY2 ]>")]
        public void A_monitor_is_the_primary_one_or_one_by_its_device(string device, string text)
        {
            Write(new FlowArea { Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = device }).ShouldBe(text);
        }

        [Fact]
        public void A_part_of_the_screen_is_in_pixels_or_in_shares_of_it()
        {
            Write(new FlowArea { Type = FlowAreaTypeEnum.CUSTOM, SizingMode = AreaSizingModeEnum.ABSOLUTE_PX, LocationX = -10, LocationY = 20, Width = 300, Height = 200 }).ShouldBe("on screen   offset -10 20  size 300 200");
            Write(new FlowArea { Type = FlowAreaTypeEnum.CUSTOM, SizingMode = AreaSizingModeEnum.RATIO, RatioX = 0.5f, RatioY = 0f, RatioWidth = 0.25f, RatioHeight = 1f }).ShouldBe("on screen   ratio 0.50 0.00  size 0.25 1.00");
        }

        [Fact]
        public void An_area_inside_another_names_it()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };

            Write(new FlowArea { Type = FlowAreaTypeEnum.CUSTOM, ParentFlowArea = browser, SizingMode = AreaSizingModeEnum.ABSOLUTE_PX, LocationX = 1, LocationY = 2, Width = 3, Height = 4 }).ShouldBe("inside <[ Browser ]>   offset 1 2  size 3 4");
            Write(new FlowArea { Type = FlowAreaTypeEnum.CUSTOM, ParentFlowArea = browser, SizingMode = AreaSizingModeEnum.RATIO, RatioX = 0.5f, RatioY = 0.25f, RatioWidth = 0.75f, RatioHeight = 1f }).ShouldBe("inside <[ Browser ]>   ratio 0.50 0.25  size 0.75 1.00");
        }

        // ================================================================
        // What every kind can have
        // ================================================================

        [Fact]
        public void The_main_area_says_so_first()
        {
            Write(new FlowArea { IsMain = true, Type = FlowAreaTypeEnum.MONITOR }).ShouldBe("main   monitor primary");
        }

        // No setting inherits the parent's, and no DPI leaves pixels as they are.
        [Theory]
        [InlineData(null, 0, "monitor primary")]
        [InlineData(ScalesWithEnum.DPI, 0, "monitor primary   scales with dpi")]
        [InlineData(ScalesWithEnum.AREA, 0, "monitor primary   scales with area 4:3")]
        [InlineData(null, 1, "monitor primary   at 1dpi")]
        [InlineData(ScalesWithEnum.DPI, 120, "monitor primary   scales with dpi   at 120dpi")]
        public void How_an_area_scales_stands_last(ScalesWithEnum? scalesWith, int dpi, string text)
        {
            Write(new FlowArea { Type = FlowAreaTypeEnum.MONITOR, ScalesWith = scalesWith, AspectRatioWidth = 4, AspectRatioHeight = 3, AuthoredDpi = dpi }).ShouldBe(text);
        }
    }
}
