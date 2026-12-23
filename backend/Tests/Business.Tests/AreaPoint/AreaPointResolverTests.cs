using System.Drawing;

using Business.AreaPoint;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Business.AreaPointResolution;
using Core.Models.Database;

namespace Business.Tests.AreaPoint
{
    public sealed class AreaPointResolverTests
    {
        private const string Secondary = @"\\.\DISPLAY2";

        // A 4K primary at 125%, and a 1080p monitor at 100% to its right.
        private readonly FakeScreenService _screen = new FakeScreenService()
            .WithMonitor(@"\\.\DISPLAY1", new Rectangle(0, 0, 3840, 2160), 120, isPrimary: true)
            .WithMonitor(Secondary, new Rectangle(3840, 0, 1920, 1080), 96);

        private readonly FakeWindowService _windows = new FakeWindowService();
        private readonly FakeBrowserTabService _tabs = new FakeBrowserTabService();

        private AreaPointResolver Resolver()
        {
            return new AreaPointResolver(null!, _windows, _screen, Tabs());
        }

        private BrowserTabFinder Tabs()
        {
            return new BrowserTabFinder(_windows, _tabs, TimeProvider.System);
        }

        private static FlowArea Primary(ScalesWithEnum? scalesWith = null)
        {
            return new FlowArea { Id = 1, Name = "Screen", Type = FlowAreaTypeEnum.MONITOR, ScalesWith = scalesWith };
        }

        private static FlowArea Inside(FlowArea parent, Rectangle pixels, int authoredDpi, ScalesWithEnum? scalesWith = null)
        {
            return new FlowArea
            {
                Id = 2,
                Name = "Region",
                Type = FlowAreaTypeEnum.CUSTOM,
                ParentFlowAreaId = parent.Id,
                ParentFlowArea = parent,
                SizingMode = AreaSizingModeEnum.ABSOLUTE_PX,
                LocationX = pixels.X,
                LocationY = pixels.Y,
                Width = pixels.Width,
                Height = pixels.Height,
                AuthoredDpi = authoredDpi,
                ScalesWith = scalesWith,
            };
        }

        private static FlowArea OnScreen(Rectangle pixels)
        {
            return new FlowArea { Name = "Drawn", Type = FlowAreaTypeEnum.CUSTOM, LocationX = pixels.X, LocationY = pixels.Y, Width = pixels.Width, Height = pixels.Height };
        }

        // ================================================================
        // Monitors
        // ================================================================

        [Fact]
        public void An_empty_device_name_is_the_primary_monitor()
        {
            AreaResolution area = Resolver().ResolveArea(Primary());

            area.IsResolved.ShouldBeTrue();
            area.Bounds.ShouldBe(new Rectangle(0, 0, 3840, 2160));
            area.Dpi.ShouldBe(120);
        }

        [Fact]
        public void A_named_monitor_is_found_whatever_the_case()
        {
            AreaResolution area = Resolver().ResolveArea(new FlowArea { Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = @"\\.\display2" });

            area.Bounds.ShouldBe(new Rectangle(3840, 0, 1920, 1080));
            area.Dpi.ShouldBe(96);
        }

        [Fact]
        public void A_monitor_that_is_not_connected_fails_naming_it()
        {
            AreaResolution area = Resolver().ResolveArea(new FlowArea { Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = @"\\.\DISPLAY9" });

            area.IsResolved.ShouldBeFalse();
            area.Error.ShouldBe(@"Monitor ""\\.\DISPLAY9"" is not connected.");
        }

        // ================================================================
        // Which DPI an area has
        // ================================================================

        [Theory]
        [InlineData(3000, 120)]
        [InlineData(3500, 96)]
        public void An_area_across_two_monitors_takes_the_DPI_of_the_one_holding_most_of_it(int x, int dpi)
        {
            Resolver().ResolveArea(OnScreen(new Rectangle(x, 0, 1000, 100))).Dpi.ShouldBe(dpi);
        }

        [Fact]
        public void An_area_on_no_monitor_takes_the_primary_DPI()
        {
            Resolver().ResolveArea(OnScreen(new Rectangle(-5000, -5000, 100, 100))).Dpi.ShouldBe(120);
        }

        [Fact]
        public void With_no_monitors_at_all_the_DPI_is_96()
        {
            _screen.Monitors.Clear();

            Resolver().ResolveArea(OnScreen(new Rectangle(0, 0, 100, 100))).Dpi.ShouldBe(96);
        }

        // ================================================================
        // What an area scales with
        // ================================================================

        [Fact]
        public void An_area_with_nothing_set_and_no_parent_scales_with_DPI()
        {
            Resolver().ResolveArea(Primary()).ScalesWith.ShouldBe(ScalesWithEnum.DPI);
        }

        [Fact]
        public void A_child_with_nothing_set_follows_its_parent()
        {
            FlowArea child = Inside(Primary(ScalesWithEnum.AREA), new Rectangle(0, 0, 10, 10), 0);

            Resolver().ResolveArea(child).ScalesWith.ShouldBe(ScalesWithEnum.AREA);
        }

        [Fact]
        public void A_child_that_says_otherwise_keeps_its_own()
        {
            FlowArea child = Inside(Primary(ScalesWithEnum.DPI), new Rectangle(0, 0, 10, 10), 0, ScalesWithEnum.AREA);

            Resolver().ResolveArea(child).ScalesWith.ShouldBe(ScalesWithEnum.AREA);
        }

        // ================================================================
        // What a template inside an area is sized by
        // ================================================================

        [Fact]
        public void A_game_s_own_area_is_measured_on_itself_with_its_shape()
        {
            FlowArea game = Primary(ScalesWithEnum.AREA);
            game.AspectRatioWidth = 21;
            game.AspectRatioHeight = 9;

            AreaResolution area = Resolver().ResolveArea(game);

            area.ScalingAreaSize.ShouldBe(new Size(3840, 2160));
            (area.AspectRatioWidth, area.AspectRatioHeight).ShouldBe((21, 9));
        }

        [Fact]
        public void A_region_following_a_game_is_measured_on_the_whole_game_with_its_shape()
        {
            FlowArea game = Primary(ScalesWithEnum.AREA);
            game.AspectRatioWidth = 4;
            game.AspectRatioHeight = 3;
            FlowArea region = Inside(game, new Rectangle(10, 20, 300, 200), 0);

            AreaResolution area = Resolver().ResolveArea(region);

            area.Bounds.ShouldBe(new Rectangle(10, 20, 300, 200));
            area.ScalingAreaSize.ShouldBe(new Size(3840, 2160));
            (area.AspectRatioWidth, area.AspectRatioHeight).ShouldBe((4, 3));
        }

        // A canvas in a web page is a game of its own.
        [Fact]
        public void A_region_with_its_own_area_size_is_a_game_of_its_own()
        {
            FlowArea region = Inside(Primary(ScalesWithEnum.DPI), new Rectangle(10, 20, 300, 200), 0, ScalesWithEnum.AREA);
            region.AspectRatioWidth = 21;
            region.AspectRatioHeight = 9;

            AreaResolution area = Resolver().ResolveArea(region);

            area.ScalingAreaSize.ShouldBe(new Size(300, 200));
            (area.AspectRatioWidth, area.AspectRatioHeight).ShouldBe((21, 9));
        }

        [Fact]
        public void A_DPI_area_is_measured_on_itself_even_inside_a_game()
        {
            FlowArea region = Inside(Primary(ScalesWithEnum.AREA), new Rectangle(10, 20, 300, 200), 0, ScalesWithEnum.DPI);

            Resolver().ResolveArea(region).ScalingAreaSize.ShouldBe(new Size(300, 200));
        }

        // ================================================================
        // Child areas
        // ================================================================

        [Fact]
        public void A_child_in_pixels_grows_with_a_DPI_parent_by_the_DPI_it_was_captured_at()
        {
            FlowArea child = Inside(Primary(ScalesWithEnum.DPI), new Rectangle(10, 20, 100, 50), authoredDpi: 60);

            Resolver().ResolveArea(child).Bounds.ShouldBe(new Rectangle(20, 40, 200, 100));
        }

        [Fact]
        public void A_child_in_pixels_keeps_its_pixels_inside_a_parent_that_scales_with_its_size()
        {
            FlowArea child = Inside(Primary(ScalesWithEnum.AREA), new Rectangle(10, 20, 100, 50), authoredDpi: 60);

            Resolver().ResolveArea(child).Bounds.ShouldBe(new Rectangle(10, 20, 100, 50));
        }

        [Fact]
        public void A_child_with_no_DPI_recorded_keeps_its_pixels()
        {
            FlowArea child = Inside(Primary(ScalesWithEnum.DPI), new Rectangle(10, 20, 100, 50), authoredDpi: 0);

            Resolver().ResolveArea(child).Bounds.ShouldBe(new Rectangle(10, 20, 100, 50));
        }

        [Fact]
        public void A_child_in_percent_is_a_fraction_of_its_parent()
        {
            FlowArea child = Inside(Primary(), Rectangle.Empty, 0);
            child.SizingMode = AreaSizingModeEnum.RATIO;
            child.RatioX = 0.25f;
            child.RatioY = 0.5f;
            child.RatioWidth = 0.5f;
            child.RatioHeight = 0.25f;

            Resolver().ResolveArea(child).Bounds.ShouldBe(new Rectangle(960, 1080, 1920, 540));
        }

        [Fact]
        public void A_child_is_cropped_to_its_parent_and_fails_when_nothing_is_left()
        {
            FlowArea partly = Inside(Primary(), new Rectangle(3800, 0, 100, 100), 0);
            FlowArea outside = Inside(Primary(), new Rectangle(5000, 0, 100, 100), 0);

            Resolver().ResolveArea(partly).Bounds.ShouldBe(new Rectangle(3800, 0, 40, 100));
            Resolver().ResolveArea(outside).Error.ShouldBe(@"""Region"" falls outside the area it sits in.");
        }

        // ================================================================
        // Windows
        // ================================================================

        [Fact]
        public void An_application_area_is_its_window()
        {
            _windows.With(new WindowHandle(41), "explorer").With(new WindowHandle(42), "chrome").With(new WindowHandle(43), "chrome");
            _windows.Bounds = new Rectangle(100, 100, 800, 600);

            AreaResolution area = Resolver().ResolveArea(new FlowArea { Name = "Browser", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "chrome" });

            (area.Bounds, area.Window).ShouldBe((new Rectangle(100, 100, 800, 600), new WindowHandle(42)));
        }

        [Fact]
        public void An_application_with_no_window_fails_naming_the_area()
        {
            Resolver().ResolveArea(new FlowArea { Name = "Browser", Type = FlowAreaTypeEnum.APPLICATION }).Error.ShouldBe(@"No window matches ""Browser"".");
        }

        [Fact]
        public void A_minimised_window_has_no_area()
        {
            _windows.With(new WindowHandle(42), "chrome");
            _windows.Bounds = Rectangle.Empty;

            Resolver().ResolveArea(new FlowArea { Name = "Browser", Type = FlowAreaTypeEnum.APPLICATION }).IsResolved.ShouldBeFalse();
        }

        // ================================================================
        // Browser tabs
        // ================================================================

        private static FlowArea Tab(string address)
        {
            return new FlowArea { Name = "Cart", Type = FlowAreaTypeEnum.BROWSER_TAB, ProcessName = "chrome", TabAddress = address };
        }

        // The address bar leaves out https:// and www., and a page under the address is still it. The
        // front window is another browser's, with the same page open.
        [Fact]
        public void A_browser_tab_in_front_of_any_window_of_its_browser_is_its_page()
        {
            _windows.With(new WindowHandle(3), "firefox").With(new WindowHandle(1), "chrome").With(new WindowHandle(2), "chrome");
            _tabs.With(new WindowHandle(1), 0, "news.example.com")
                .With(new WindowHandle(2), 1, "mail.example.com", "shop.example.com/cart?item=4")
                .With(new WindowHandle(3), 0, "shop.example.com/cart");

            AreaResolution resolved = Resolver().ResolveArea(Tab("https://www.shop.example.com/cart"));

            (resolved.IsResolved, resolved.Bounds, resolved.Window).ShouldBe((true, _tabs.Page, new WindowHandle(2)));
        }

        // A read asks the browser hundreds of questions, and a search that waits repeats it.
        [Fact]
        public void A_search_reads_each_browser_window_once_until_it_finds_the_tab()
        {
            _windows.With(new WindowHandle(1), "chrome").With(new WindowHandle(2), "chrome").With(new WindowHandle(3), "chrome");
            _tabs.With(new WindowHandle(1), 0, "news.example.com")
                .With(new WindowHandle(2), 0, "shop.example.com/cart")
                .With(new WindowHandle(3), 0, "mail.example.com");

            Resolver().ResolveArea(Tab("shop.example.com/cart")).IsResolved.ShouldBeTrue();

            _tabs.Reads.ShouldBe([new WindowHandle(1), new WindowHandle(2)]);
        }

        // It describes its page only once something has asked.
        [Fact]
        public void A_browser_whose_first_read_has_no_page_yet_is_read_once_more()
        {
            _windows.With(new WindowHandle(1), "chrome");
            _tabs.With(new WindowHandle(1), 0, "shop.example.com/cart");
            _tabs.ReadsWithoutPage = 1;

            AreaResolution resolved = Resolver().ResolveArea(Tab("shop.example.com/cart"));

            (resolved.IsResolved, resolved.Bounds).ShouldBe((true, _tabs.Page));
            _tabs.Reads.Count.ShouldBe(2);
        }

        // A search never switches tabs behind the user's back.
        [Fact]
        public void A_browser_tab_behind_another_is_not_on_screen()
        {
            _windows.With(new WindowHandle(1), "chrome");
            _tabs.With(new WindowHandle(1), 0, "news.example.com", "shop.example.com/cart");

            AreaResolution resolved = Resolver().ResolveArea(Tab("shop.example.com/cart"));

            resolved.IsResolved.ShouldBeFalse();
            resolved.Error.ShouldBe("No chrome window has \"shop.example.com/cart\" in front, so \"Cart\" is not on screen.");
            _tabs.Selected.ShouldBeEmpty();
        }

        [Fact]
        public void A_browser_tab_whose_page_cannot_be_measured_has_no_area()
        {
            _windows.With(new WindowHandle(1), "chrome");
            _tabs.With(new WindowHandle(1), 0, "shop.example.com/cart");
            _tabs.Page = Rectangle.Empty;

            Resolver().ResolveArea(Tab("shop.example.com/cart")).IsResolved.ShouldBeFalse();
        }

        // ================================================================
        // Points
        // ================================================================

        [Fact]
        public void A_point_measured_from_nothing_is_a_screen_coordinate()
        {
            PointResolution point = Resolver().ResolvePoint(new FlowPoint { LocationX = 12, LocationY = -5 });

            point.Point.ShouldBe(new Point(12, -5));
        }

        [Fact]
        public void A_point_in_pixels_grows_by_its_own_DPI_not_its_areas()
        {
            FlowArea screen = Primary(ScalesWithEnum.DPI);
            screen.AuthoredDpi = 96;

            PointResolution point = Resolver().ResolvePoint(new FlowPoint { FlowArea = screen, FlowAreaId = 1, LocationX = 100, LocationY = 40, AuthoredDpi = 60 });

            point.Point.ShouldBe(new Point(200, 80));
        }

        [Fact]
        public void A_point_in_percent_is_a_fraction_of_its_area()
        {
            PointResolution point = Resolver().ResolvePoint(new FlowPoint { FlowArea = Primary(), FlowAreaId = 1, OffsetMode = AreaSizingModeEnum.RATIO, RatioX = 0.5f, RatioY = 0.25f });

            point.Point.ShouldBe(new Point(1920, 540));
        }

        // The location form's Test, before the location is saved.
        [Fact]
        public async Task A_point_not_saved_yet_is_measured_from_its_saved_area()
        {
            using TestDatabase database = new TestDatabase();
            int areaId;
            using (DataAccess.AppDbContext db = database.CreateDbContext())
            {
                Flow flow = new Flow { Name = "Flow" };
                FlowArea area = new FlowArea { Name = "Screen", Type = FlowAreaTypeEnum.MONITOR, Flow = flow };
                db.FlowAreas.Add(area);
                db.SaveChanges();
                areaId = area.Id;
            }

            AreaPointResolver resolver = new AreaPointResolver(database, _windows, _screen, Tabs());
            FlowPoint unsaved = new FlowPoint { FlowAreaId = areaId, OffsetMode = AreaSizingModeEnum.RATIO, RatioX = 0.5f, RatioY = 0.25f };

            PointResolution point = await resolver.ResolvePointAsync(unsaved, TestToken.Ct);

            point.Point.ShouldBe(new Point(1920, 540));
        }

        [Fact]
        public void A_point_outside_its_area_is_brought_to_its_edge()
        {
            PointResolution point = Resolver().ResolvePoint(new FlowPoint { FlowArea = Primary(), FlowAreaId = 1, LocationX = 9000, LocationY = -10 });

            point.Point.ShouldBe(new Point(3839, 0));
        }

        [Fact]
        public void A_point_in_an_area_that_cannot_be_found_fails_with_the_areas_reason()
        {
            PointResolution point = Resolver().ResolvePoint(new FlowPoint { FlowArea = new FlowArea { Name = "Browser", Type = FlowAreaTypeEnum.APPLICATION }, FlowAreaId = 3 });

            point.Error.ShouldBe(@"No window matches ""Browser"".");
        }
    }
}
