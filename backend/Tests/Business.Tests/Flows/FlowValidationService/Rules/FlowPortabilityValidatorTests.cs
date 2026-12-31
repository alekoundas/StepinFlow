using Business.Flows.FlowValidationService.Rules;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using static Business.Tests.Flows.Issues;

namespace Business.Tests.Flows
{
    /// <summary>What a flow brings along from the screen it was made on: screen coordinates, and monitors by name.</summary>
    public sealed class FlowPortabilityValidatorTests
    {
        private const int DELETED_ID = 99;

        private readonly List<FlowArea> _areas = [];
        private readonly List<FlowPoint> _points = [];
        private readonly HashSet<string> _connected = ["DP-1"];

        private int Area(string name, FlowAreaTypeEnum type, int? parentId = null, string monitor = "")
        {
            _areas.Add(new FlowArea { Id = _areas.Count + 1, Name = name, Type = type, ParentFlowAreaId = parentId, MonitorDeviceName = monitor });

            return _areas.Count;
        }

        private int Point(string name, int? areaId = null)
        {
            _points.Add(new FlowPoint { Id = _points.Count + 1, Name = name, FlowAreaId = areaId });

            return _points.Count;
        }

        private List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> IssuesOf(int? areaId = null, int? pointId = null, int? endPointId = null)
        {
            FlowStep step = new FlowStep { Id = 5, Name = "Do it", FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, FlowAreaId = areaId, FlowPointId = pointId, FlowPointEndId = endPointId };
            FlowValidationResultDto result = new FlowValidationResultDto();
            FlowPortabilityValidator.Validate([step], _areas, _points, _connected, result);
            result.Issues.Count.ShouldBe(On(result, step).Count);

            return On(result, step);
        }

        // ================================================================
        // Screen coordinates
        // ================================================================

        private static (ValidationSeverityEnum, FlowValidationCodeEnum, string) AreaOnScreen(string name)
        {
            return Warning(FlowValidationCodeEnum.SCREEN_COORDINATES, $"\"{name}\" is placed in screen coordinates, so this step only works on a screen laid out like this one. Put it inside a window or a monitor.");
        }

        private static (ValidationSeverityEnum, FlowValidationCodeEnum, string) PointOnScreen(string name)
        {
            return Warning(FlowValidationCodeEnum.SCREEN_COORDINATES, $"\"{name}\" is a screen coordinate, so this step only works on a screen laid out like this one. Measure it from a window or a monitor.");
        }

        [Fact]
        public void A_region_in_nothing_and_whatever_is_in_it_are_in_screen_coordinates()
        {
            int box = Area("Drawn box", FlowAreaTypeEnum.CUSTOM);
            int inside = Area("Inside the box", FlowAreaTypeEnum.CUSTOM, box);

            IssuesOf(areaId: box).ShouldBe([AreaOnScreen("Drawn box")]);
            IssuesOf(areaId: inside).ShouldBe([AreaOnScreen("Inside the box")]);
        }

        [Theory]
        [InlineData(FlowAreaTypeEnum.APPLICATION)]
        [InlineData(FlowAreaTypeEnum.BROWSER_TAB)]
        [InlineData(FlowAreaTypeEnum.MONITOR)]
        public void A_window_a_tab_a_monitor_and_what_is_in_them_are_not(FlowAreaTypeEnum type)
        {
            int area = Area("Browser", type);
            int region = Area("Header", FlowAreaTypeEnum.CUSTOM, area);
            int deeper = Area("Logo", FlowAreaTypeEnum.CUSTOM, region);

            IssuesOf(areaId: area).ShouldBeEmpty();
            IssuesOf(areaId: region).ShouldBeEmpty();
            IssuesOf(areaId: deeper).ShouldBeEmpty();
            IssuesOf(pointId: Point("Corner", area), endPointId: Point("Middle", deeper)).ShouldBeEmpty();
        }

        [Fact]
        public void A_point_measured_from_nothing_or_from_a_region_in_nothing_is_a_screen_coordinate()
        {
            int loose = Point("Loose");
            int inside = Point("Inside", Area("Inside the box", FlowAreaTypeEnum.CUSTOM, Area("Drawn box", FlowAreaTypeEnum.CUSTOM)));

            IssuesOf(pointId: loose).ShouldBe([PointOnScreen("Loose")]);
            IssuesOf(endPointId: inside).ShouldBe([PointOnScreen("Inside")]);
        }

        [Fact]
        public void A_step_is_told_its_area_and_each_of_its_points()
        {
            int box = Area("Drawn box", FlowAreaTypeEnum.CUSTOM);

            IssuesOf(box, Point("Start"), Point("End", box)).ShouldBe([AreaOnScreen("Drawn box"), PointOnScreen("Start"), PointOnScreen("End")]);
        }

        [Fact]
        public void Each_step_is_told_its_own()
        {
            int box = Area("Drawn box", FlowAreaTypeEnum.CUSTOM);
            FlowStep first = new FlowStep { Id = 1, Name = "Find", FlowAreaId = box };
            FlowStep second = new FlowStep { Id = 2, Name = "Wait" };
            FlowStep third = new FlowStep { Id = 3, Name = "Find again", FlowAreaId = box };
            FlowValidationResultDto result = new FlowValidationResultDto();

            FlowPortabilityValidator.Validate([first, second, third], _areas, _points, _connected, result);

            result.Issues.Select(x => (x.FlowStepId, x.FlowStepName)).ShouldBe([(1, "Find"), (3, "Find again")]);
        }

        // Followed by a method calling itself, parents that circle back overflowed the stack.
        [Fact]
        public void What_is_not_the_flows_or_circles_back_is_not_judged()
        {
            int first = Area("First", FlowAreaTypeEnum.CUSTOM, 2);
            int second = Area("Second", FlowAreaTypeEnum.CUSTOM, first);
            int orphan = Area("Orphan", FlowAreaTypeEnum.CUSTOM, DELETED_ID);

            IssuesOf(areaId: second).ShouldBeEmpty();
            IssuesOf(areaId: orphan).ShouldBeEmpty();
            IssuesOf(areaId: DELETED_ID).ShouldBeEmpty();
            IssuesOf(pointId: DELETED_ID).ShouldBeEmpty();
            IssuesOf(pointId: Point("Left behind", DELETED_ID)).ShouldBeEmpty();
        }

        // ================================================================
        // Monitors
        // ================================================================

        private static (ValidationSeverityEnum, FlowValidationCodeEnum, string) NotConnected(string area, string monitor)
        {
            return Error(FlowValidationCodeEnum.MONITOR_NOT_CONNECTED, $"\"{area}\" is on monitor \"{monitor}\", which is not connected. Pick a connected monitor for it, or Primary.");
        }

        // As in a flow made on another PC, or on Windows and executed on Linux, which names its
        // monitors by their connectors.
        [Fact]
        public void An_area_on_a_monitor_that_is_not_connected_is_an_error_naming_it()
        {
            int screen = Area("Right screen", FlowAreaTypeEnum.MONITOR, monitor: @"\\.\DISPLAY2");
            int toolbar = Area("Toolbar", FlowAreaTypeEnum.CUSTOM, screen);
            int button = Area("Button", FlowAreaTypeEnum.CUSTOM, toolbar);

            IssuesOf(areaId: screen).ShouldBe([NotConnected("Right screen", @"\\.\DISPLAY2")]);
            IssuesOf(areaId: button).ShouldBe([NotConnected("Right screen", @"\\.\DISPLAY2")]);
            IssuesOf(pointId: Point("Start", screen)).ShouldBe([NotConnected("Right screen", @"\\.\DISPLAY2")]);
            IssuesOf(endPointId: Point("End", toolbar)).ShouldBe([NotConnected("Right screen", @"\\.\DISPLAY2")]);
        }

        [Fact]
        public void Each_missing_monitor_is_told_once_a_step()
        {
            int right = Area("Right screen", FlowAreaTypeEnum.MONITOR, monitor: "HDMI-1");
            int left = Area("Left screen", FlowAreaTypeEnum.MONITOR, monitor: "HDMI-2");

            IssuesOf(right, Point("Start", right), Point("End", left)).ShouldBe([NotConnected("Right screen", "HDMI-1"), NotConnected("Left screen", "HDMI-2")]);
        }

        // Primary is on every PC.
        [Fact]
        public void A_connected_monitor_and_Primary_are_fine()
        {
            int primary = Area("Primary", FlowAreaTypeEnum.MONITOR);
            int connected = Area("Left screen", FlowAreaTypeEnum.MONITOR, monitor: "DP-1");

            IssuesOf(primary, Point("Start", connected), Point("End", primary)).ShouldBeEmpty();
        }

        // Linux names its monitors only once desktop control is given, so until then none is known.
        [Fact]
        public void With_no_monitor_known_none_is_told_missing()
        {
            _connected.Clear();

            IssuesOf(areaId: Area("Right screen", FlowAreaTypeEnum.MONITOR, monitor: "HDMI-1")).ShouldBeEmpty();
        }

        // Only a region is placed in its parent. A window is found wherever it is.
        [Theory]
        [InlineData(FlowAreaTypeEnum.APPLICATION)]
        [InlineData(FlowAreaTypeEnum.BROWSER_TAB)]
        public void A_window_is_on_no_monitor(FlowAreaTypeEnum type)
        {
            int screen = Area("Right screen", FlowAreaTypeEnum.MONITOR, monitor: "HDMI-1");
            int window = Area("Browser", type, screen);

            IssuesOf(areaId: window).ShouldBeEmpty();
            IssuesOf(areaId: Area("Header", FlowAreaTypeEnum.CUSTOM, window)).ShouldBeEmpty();
        }
    }
}
