using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A flow with what its tabs show: its areas, locations and inputs.</summary>
    public sealed class GetFlowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_flow_comes_with_its_own_fields()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in", Description = "Signs in.", IsSubFlow = true, IsQaTest = true });

            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", id);

            (flow.Id, flow.Name, flow.Description, flow.IsSubFlow, flow.IsQaTest).ShouldBe((id, "Log in", "Signs in.", true, true));
        }

        [Fact]
        public async Task Its_areas_come_by_name_with_their_parent_and_how_many_steps_use_them()
        {
            FlowArea window = new FlowArea
            {
                Name = "Shop",
                Type = FlowAreaTypeEnum.APPLICATION,
                IsMain = true,
                ProcessName = "chrome.exe",
                TitlePattern = "Swag",
                TitleMatchMode = TitleMatchModeEnum.CONTAINS,
                IgnoreWindowBorders = false,
                LaunchCommand = "chrome.exe",
                TabAddress = "example.com",
                ScalesWith = ScalesWithEnum.AREA,
                AspectRatioWidth = 21,
                AspectRatioHeight = 9,
                AuthoredDpi = 144,
            };
            FlowArea basket = new FlowArea
            {
                Name = "Basket",
                Type = FlowAreaTypeEnum.CUSTOM,
                ParentFlowArea = window,
                SizingMode = AreaSizingModeEnum.RATIO,
                LocationX = 1,
                LocationY = 2,
                Width = 3,
                Height = 4,
                RatioX = 0.1f,
                RatioY = 0.2f,
                RatioWidth = 0.3f,
                RatioHeight = 0.4f,
                MonitorDeviceName = "DISPLAY2",
            };
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find", FlowArea = basket };
            int id = _app.Database.SaveFlow(new Flow { Name = "Buy", FlowAreas = [window, basket] }, search);

            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", id);

            flow.FlowAreas.Select(x => (x.Name, x.ParentName, x.FlowStepsCount)).ShouldBe([("Basket", "Shop", 1), ("Shop", string.Empty, 0)]);

            FlowAreaDto parent = flow.FlowAreas.Last();
            (parent.Id, parent.FlowId, parent.Type, parent.IsMain, parent.ParentFlowAreaId).ShouldBe((window.Id, id, FlowAreaTypeEnum.APPLICATION, true, null));
            (parent.ProcessName, parent.TitlePattern, parent.TitleMatchMode, parent.IgnoreWindowBorders).ShouldBe(("chrome.exe", "Swag", TitleMatchModeEnum.CONTAINS, false));
            (parent.LaunchCommand, parent.TabAddress).ShouldBe(("chrome.exe", "example.com"));
            (parent.ScalesWith, parent.AspectRatioWidth, parent.AspectRatioHeight, parent.AuthoredDpi).ShouldBe((ScalesWithEnum.AREA, 21, 9, 144));

            FlowAreaDto child = flow.FlowAreas.First();
            (child.Id, child.Type, child.ParentFlowAreaId, child.SizingMode, child.MonitorDeviceName).ShouldBe((basket.Id, FlowAreaTypeEnum.CUSTOM, window.Id, AreaSizingModeEnum.RATIO, "DISPLAY2"));
            (child.LocationX, child.LocationY, child.Width, child.Height).ShouldBe((1, 2, 3, 4));
            (child.RatioX, child.RatioY, child.RatioWidth, child.RatioHeight).ShouldBe((0.1f, 0.2f, 0.3f, 0.4f));
        }

        [Fact]
        public async Task Its_locations_come_by_name_with_their_area_and_every_step_that_starts_or_ends_there()
        {
            FlowArea area = new FlowArea { Name = "Map", Type = FlowAreaTypeEnum.MONITOR };
            FlowPoint start = new FlowPoint { Name = "Start", FlowArea = area, OffsetMode = AreaSizingModeEnum.RATIO, RatioX = 0.25f, RatioY = 0.5f, AuthoredDpi = 96 };
            FlowPoint end = new FlowPoint { Name = "End", LocationX = 300, LocationY = -20 };
            FlowStep drag = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "Drag", FlowPoint = start, FlowPointEnd = end };
            FlowStep back = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Back", FlowPoint = start };
            int id = _app.Database.SaveFlow(new Flow { Name = "Pan", FlowAreas = [area], FlowPoints = [start, end] }, drag, back);

            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", id);

            flow.FlowPoints.Select(x => (x.Name, x.FlowAreaName, x.FlowStepsCount)).ShouldBe([("End", string.Empty, 1), ("Start", "Map", 2)]);
            FlowPointDto first = flow.FlowPoints.First();
            (first.Id, first.FlowId, first.FlowAreaId, first.OffsetMode, first.LocationX, first.LocationY).ShouldBe((end.Id, id, null, AreaSizingModeEnum.ABSOLUTE_PX, 300, -20));
            FlowPointDto last = flow.FlowPoints.Last();
            (last.FlowAreaId, last.OffsetMode, last.RatioX, last.RatioY, last.AuthoredDpi).ShouldBe((area.Id, AreaSizingModeEnum.RATIO, 0.25f, 0.5f, 96));
        }

        // The form says that a password is saved, never which.
        [Fact]
        public async Task Its_inputs_come_in_their_order_and_a_saved_secret_only_as_saved()
        {
            FlowInput password = new FlowInput { Name = "password", IsSecret = true, SecretValue = "hunter2", OrderNumber = 1 };
            FlowInput pin = new FlowInput { Name = "pin", IsSecret = true, OrderNumber = 2 };
            FlowInput player = new FlowInput { Name = "player", DefaultValue = "Ann", OrderNumber = 0 };
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in", FlowInputs = [password, pin, player] });

            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", id);

            flow.FlowInputs.Select(x => (x.Name, x.DefaultValue, x.IsSecret, x.HasSecretValue, x.OrderNumber)).ShouldBe([
                ("player", "Ann", false, false, 0),
                ("password", string.Empty, true, true, 1),
                ("pin", string.Empty, true, false, 2),
            ]);
            flow.FlowInputs.ShouldAllBe(x => x.NewSecretValue == string.Empty && x.FlowId == id);
        }

        [Fact]
        public async Task A_flow_that_is_not_there_is_refused()
        {
            (await _app.RefusedAsync("Flow.get", 7)).ShouldBe("Entity doesnt exist in the Database!");
        }
    }
}
