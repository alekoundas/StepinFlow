using Platform.Linux.Models;
using Platform.Linux.Screen;
using System.Drawing;

namespace Platform.Linux.Tests.Screen
{
    public sealed class MonitorLayoutTests
    {
        [Fact]
        public void At_100_percent_physical_pixels_are_the_logical_ones()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1920, 1080))],
                [new Size(1920, 1080)],
                [Output("DP-1", new Rectangle(0, 0, 1920, 1080), 1)]);

            SharedMonitor monitor = monitors.ShouldHaveSingleItem();
            monitor.Bounds.ShouldBe(new Rectangle(0, 0, 1920, 1080));
            MonitorLayout.ToStreamLogical(monitor, new Point(960, 540)).ShouldBe(new PointF(960, 540));
        }

        [Fact]
        public void At_200_percent_a_physical_pixel_is_half_a_logical_one()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1280, 720))],
                [new Size(2560, 1440)],
                [Output("eDP-1", new Rectangle(0, 0, 1280, 720), 2)]);

            SharedMonitor monitor = monitors.ShouldHaveSingleItem();
            monitor.Bounds.ShouldBe(new Rectangle(0, 0, 2560, 1440));
            MonitorLayout.ToStreamLogical(monitor, new Point(1281, 720)).ShouldBe(new PointF(640.5f, 360));
        }

        // The left one at 200% is 2560 pixels wide but sits in 1280 logical ones. At their logical
        // corners in pixels the right one would start inside it.
        [Fact]
        public void Monitors_at_different_scales_do_not_overlap()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1280, 720)), Stream(42, new Rectangle(1280, 0, 1920, 1080))],
                [new Size(2560, 1440), new Size(1920, 1080)],
                [Output("eDP-1", new Rectangle(0, 0, 1280, 720), 2), Output("DP-1", new Rectangle(1280, 0, 1920, 1080), 1)]);

            monitors[0].Bounds.ShouldBe(new Rectangle(0, 0, 2560, 1440));
            monitors[1].Bounds.ShouldBe(new Rectangle(2560, 0, 1920, 1080));
            monitors[0].Bounds.IntersectsWith(monitors[1].Bounds).ShouldBeFalse();
        }

        [Fact]
        public void A_point_goes_to_the_stream_of_the_monitor_holding_it()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1280, 720)), Stream(42, new Rectangle(1280, 0, 1920, 1080))],
                [new Size(2560, 1440), new Size(1920, 1080)],
                []);

            SharedMonitor? holding = MonitorLayout.MonitorAt(monitors, new Point(2600, 10));

            holding.ShouldNotBeNull();
            holding.NodeId.ShouldBe(42u);
            MonitorLayout.ToStreamLogical(holding, new Point(2600, 10)).ShouldBe(new PointF(40, 10));
            MonitorLayout.MonitorAt(monitors, new Point(5000, 10)).ShouldBeNull();
        }

        [Fact]
        public void In_stream_pixels_a_point_is_its_place_on_the_monitor()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1280, 720)), Stream(42, new Rectangle(1280, 0, 1920, 1080))],
                [new Size(2560, 1440), new Size(1920, 1080)],
                []);

            MonitorLayout.ToStreamPixels(monitors[0], new Point(1281, 720)).ShouldBe(new PointF(1281, 720));
            MonitorLayout.ToStreamPixels(monitors[1], new Point(2600, 10)).ShouldBe(new PointF(40, 10));
        }

        [Fact]
        public void So_it_is_on_a_monitor_below_another()
        {
            SharedMonitor below = OneBelowAnother()[1];

            MonitorLayout.ToStreamPixels(below, new Point(100, 1500)).ShouldBe(new PointF(100, 60));
            MonitorLayout.ToStreamLogical(below, new Point(100, 1500)).ShouldBe(new PointF(100, 60));
        }

        [Fact]
        public void The_cursor_on_a_stream_is_placed_by_its_monitor()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1280, 720)), Stream(42, new Rectangle(1280, 0, 1920, 1080))],
                [new Size(2560, 1440), new Size(1920, 1080)],
                []);

            MonitorLayout.ToPhysical(monitors[1], new Point(40, 10)).ShouldBe(new Point(2600, 10));
            MonitorLayout.VirtualBounds(monitors).ShouldBe(new Rectangle(0, 0, 4480, 1440));
        }

        [Fact]
        public void A_monitor_is_named_by_the_output_at_its_logical_place()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(1920, 0, 1920, 1080)), Stream(42, new Rectangle(0, 0, 1920, 1080))],
                [new Size(1920, 1080), new Size(1920, 1080)],
                [Output("DP-1", new Rectangle(0, 0, 1920, 1080), 1), Output("HDMI-A-1", new Rectangle(1920, 0, 1920, 1080), 1)]);

            monitors[0].DeviceId.ShouldBe("HDMI-A-1");
            monitors[1].DeviceId.ShouldBe("DP-1");
            monitors[1].FriendlyName.ShouldBe("DP-1 monitor");
        }

        [Fact]
        public void The_monitor_at_the_logical_origin_is_the_primary()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(1920, 0, 1920, 1080)), Stream(42, new Rectangle(0, 0, 1920, 1080))],
                [new Size(1920, 1080), new Size(1920, 1080)],
                []);

            monitors[0].IsPrimary.ShouldBeFalse();
            monitors[1].IsPrimary.ShouldBeTrue();
        }

        // As where the person shares only some of their monitors.
        [Fact]
        public void With_none_there_the_first_is()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(3840, 0, 1920, 1080)), Stream(42, new Rectangle(1920, 0, 1920, 1080))],
                [new Size(1920, 1080), new Size(1920, 1080)],
                []);

            monitors[0].IsPrimary.ShouldBeTrue();
            monitors[1].IsPrimary.ShouldBeFalse();
        }

        // As with a screen that another one mirrors.
        [Fact]
        public void Of_two_at_the_same_place_the_first_counts()
        {
            Rectangle place = new Rectangle(0, 0, 1920, 1080);
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, place), Stream(42, place)],
                [place.Size, place.Size],
                [Output("DP-1", place, 1), Output("HDMI-A-1", place, 1)]);

            monitors.Where(x => x.IsPrimary).ShouldHaveSingleItem().NodeId.ShouldBe(41u);
            monitors[0].DeviceId.ShouldBe("DP-1");
            MonitorLayout.MonitorAt(monitors, new Point(960, 540)).ShouldNotBeNull().NodeId.ShouldBe(41u);
        }

        // Before its first image a stream's size is unknown: the output's scale stands in.
        [Fact]
        public void A_stream_with_no_image_yet_takes_its_size_from_the_output_scale()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1280, 720))],
                [Size.Empty],
                [Output("eDP-1", new Rectangle(0, 0, 1280, 720), 2)]);

            monitors.ShouldHaveSingleItem().Bounds.ShouldBe(new Rectangle(0, 0, 2560, 1440));
        }

        [Fact]
        public void With_no_output_to_say_a_scale_it_is_as_big_as_the_desktop_says()
        {
            Rectangle place = new Rectangle(0, 0, 1280, 720);

            MonitorLayout.Build([Stream(41, place)], [Size.Empty], []).ShouldHaveSingleItem().Bounds.ShouldBe(place);
            MonitorLayout.Build([Stream(41, place)], [Size.Empty], [Output("DP-1", place, 0)]).ShouldHaveSingleItem().Bounds.ShouldBe(place);
        }

        [Fact]
        public void One_that_nothing_is_known_of_yet_moves_no_other()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(1280, 0, 1280, 720)), new ScreenCastStream { NodeId = 42 }],
                [new Size(2560, 1440), Size.Empty],
                []);

            monitors[0].Bounds.ShouldBe(new Rectangle(2560, 0, 2560, 1440));
        }

        [Fact]
        public void A_stream_the_desktop_gave_no_place_takes_the_only_output_and_its_name()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [new ScreenCastStream { NodeId = 41 }],
                [new Size(3588, 1958)],
                [Output("Virtual-1", new Rectangle(1920, 0, 3588, 1958), 1)]);

            SharedMonitor monitor = monitors.ShouldHaveSingleItem();
            monitor.DeviceId.ShouldBe("Virtual-1");
            monitor.LogicalBounds.ShouldBe(new Rectangle(1920, 0, 3588, 1958));
            monitor.IsPrimary.ShouldBeTrue();
        }

        [Fact]
        public void A_stream_with_no_output_is_named_by_its_index()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1920, 1080))],
                [new Size(1920, 1080)],
                []);

            monitors.ShouldHaveSingleItem().DeviceId.ShouldBe("stream-0");
        }

        // At 200% on the left of one at 100%: 2560 pixels wide, in 1280 logical ones.
        [Theory]
        [InlineData(100, 50, 600, 400, 200, 100, 1200, 800)]
        [InlineData(1300, 50, 600, 400, 2580, 50, 600, 400)]
        [InlineData(1100, 50, 600, 400, 2380, 50, 600, 400)]
        [InlineData(900, 50, 600, 400, 1800, 100, 1200, 800)]
        [InlineData(-900, 50, 600, 400, -1800, 100, 1200, 800)]
        public void A_window_is_measured_by_the_monitor_showing_most_of_it(int x, int y, int width, int height, int left, int top, int physicalWidth, int physicalHeight)
        {
            MonitorLayout.ToPhysical(TwoScales(), new RectangleF(x, y, width, height)).ShouldBe(new Rectangle(left, top, physicalWidth, physicalHeight));
        }

        // 333 logical pixels are 416.25 physical ones.
        [Fact]
        public void At_125_percent_windows_side_by_side_still_meet()
        {
            List<SharedMonitor> monitors = MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1536, 864))],
                [new Size(1920, 1080)],
                []);

            Rectangle left = MonitorLayout.ToPhysical(monitors, new RectangleF(0, 0, 333, 864));
            Rectangle right = MonitorLayout.ToPhysical(monitors, new RectangleF(333, 0, 1203, 864));

            left.Right.ShouldBe(right.Left);
            right.Right.ShouldBe(1920);
            left.Height.ShouldBe(1080);
        }

        [Theory]
        [InlineData(1000, 400, 500, 200)]
        [InlineData(2600, 10, 1320, 10)]
        [InlineData(-100, 40, -50, 20)]
        public void A_point_goes_back_to_where_the_compositor_has_it(int x, int y, int logicalX, int logicalY)
        {
            MonitorLayout.ToLogical(TwoScales(), new Point(x, y)).ShouldBe(new PointF(logicalX, logicalY));
        }

        [Fact]
        public void On_a_monitor_below_another_too()
        {
            List<SharedMonitor> monitors = OneBelowAnother();

            MonitorLayout.ToLogical(monitors, new Point(100, 1500)).ShouldBe(new PointF(100, 780));
            MonitorLayout.ToPhysical(monitors, new RectangleF(50, 800, 600, 400)).ShouldBe(new Rectangle(50, 1520, 600, 400));
        }

        [Theory]
        [InlineData(100, 800, 450)]
        [InlineData(1300, 1600, 900)]
        public void A_size_goes_back_by_the_monitor_the_window_is_on(int x, int logicalWidth, int logicalHeight)
        {
            MonitorLayout.ToLogical(TwoScales(), new Size(1600, 900), new RectangleF(x, 50, 600, 400)).ShouldBe(new SizeF(logicalWidth, logicalHeight));
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static List<SharedMonitor> TwoScales()
        {
            return MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1280, 720)), Stream(42, new Rectangle(1280, 0, 1920, 1080))],
                [new Size(2560, 1440), new Size(1920, 1080)],
                []);
        }

        // At 100%, under one at 200%.
        private static List<SharedMonitor> OneBelowAnother()
        {
            return MonitorLayout.Build(
                [Stream(41, new Rectangle(0, 0, 1280, 720)), Stream(42, new Rectangle(0, 720, 1920, 1080))],
                [new Size(2560, 1440), new Size(1920, 1080)],
                []);
        }

        private static ScreenCastStream Stream(uint nodeId, Rectangle logical)
        {
            return new ScreenCastStream { NodeId = nodeId, Position = logical.Location, Size = logical.Size };
        }

        private static WaylandOutput Output(string name, Rectangle logical, int scale)
        {
            return new WaylandOutput { Name = name, Description = name + " monitor", LogicalBounds = logical, Scale = scale };
        }
    }
}
