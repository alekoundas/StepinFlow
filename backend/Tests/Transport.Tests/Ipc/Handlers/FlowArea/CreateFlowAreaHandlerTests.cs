using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A new area, from its form.</summary>
    public sealed class CreateFlowAreaHandlerTests : IAsyncDisposable
    {
        private static readonly string[] READ_ONLY = ["FlowStepsCount", "ParentName"];

        private readonly TestApp _app = new TestApp();
        private readonly FlowArea _window = new FlowArea { Name = "Game" };
        private readonly FlowArea _map;
        private readonly int _flowId;

        public CreateFlowAreaHandlerTests()
        {
            _map = new FlowArea { Name = "Map", ParentFlowArea = _window };
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [_window, _map] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_field_of_the_form_is_saved()
        {
            FlowAreaDto form = new FlowAreaDto();
            FormFields.ChangeAll(form);
            form.FlowId = _flowId;
            form.IsMain = false;
            form.ParentFlowAreaId = _window.Id;

            int id = await _app.CallAsync<int>("FlowArea.create", form);

            FormFields.Of(await SavedAsync(id), READ_ONLY).ShouldBe(FormFields.Of(form, READ_ONLY));
        }

        [Fact]
        public async Task An_area_that_is_no_part_of_another_can_be_the_main_one()
        {
            int id = await _app.CallAsync<int>("FlowArea.create", new FlowAreaDto { FlowId = _flowId, Name = "Shop", IsMain = true });

            FlowAreaDto saved = await SavedAsync(id);
            (saved.IsMain, saved.ParentFlowAreaId).ShouldBe((true, null));
        }

        // The dialog that adds an area fills the drop-down it was opened from with this name.
        [Fact]
        public async Task A_name_that_is_taken_gets_a_number()
        {
            int id = await _app.CallAsync<int>("FlowArea.create", new FlowAreaDto { FlowId = _flowId, Name = "Map" });

            (await SavedAsync(id)).Name.ShouldBe("Map 2");
        }

        [Fact]
        public async Task An_area_inside_one_that_is_inside_another_is_refused()
        {
            (await _app.RefusedAsync("FlowArea.create", new FlowAreaDto { FlowId = _flowId, Name = "Chest", ParentFlowAreaId = _map.Id }))
                .ShouldBe("\"Map\" is already inside \"Game\". Areas go one level deep.");
        }

        [Fact]
        public async Task A_main_area_inside_another_is_refused()
        {
            (await _app.RefusedAsync("FlowArea.create", new FlowAreaDto { FlowId = _flowId, Name = "Shop", IsMain = true, ParentFlowAreaId = _window.Id }))
                .ShouldBe("An area inside another cannot be the main area. The main area is the window itself.");
        }

        private async Task<FlowAreaDto> SavedAsync(int id)
        {
            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", _flowId);

            return flow.FlowAreas.Single(x => x.Id == id);
        }
    }
}
