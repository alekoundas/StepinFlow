using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>An area saved from its form.</summary>
    public sealed class UpdateFlowAreaHandlerTests : IAsyncDisposable
    {
        private static readonly string[] READ_ONLY = ["FlowStepsCount", "ParentName"];

        private readonly TestApp _app = new TestApp();
        private readonly FlowArea _window = new FlowArea { Name = "Game", IsMain = true };
        private readonly FlowArea _map;
        private readonly int _flowId;

        public UpdateFlowAreaHandlerTests()
        {
            _map = new FlowArea { Name = "Map", ParentFlowArea = _window };
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [_window, _map] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_field_of_the_form_is_saved_and_answered()
        {
            FlowAreaDto form = await SavedAsync(_map.Id);
            FormFields.ChangeAll(form);
            form.IsMain = false;

            FlowAreaDto answer = await _app.CallAsync<FlowAreaDto>("FlowArea.update", form);

            FormFields.Of(answer, READ_ONLY).ShouldBe(FormFields.Of(form, READ_ONLY));
            FormFields.Of(await SavedAsync(_map.Id), READ_ONLY).ShouldBe(FormFields.Of(form, READ_ONLY));
        }

        [Fact]
        public async Task An_area_can_be_taken_out_of_the_one_it_is_in()
        {
            FlowAreaDto form = await SavedAsync(_map.Id);
            form.ParentFlowAreaId = null;

            await _app.CallAsync<FlowAreaDto>("FlowArea.update", form);

            (await SavedAsync(_map.Id)).ParentFlowAreaId.ShouldBeNull();
        }

        [Fact]
        public async Task A_second_main_area_is_refused_and_nothing_is_saved()
        {
            FlowAreaDto form = await SavedAsync(_map.Id);
            form.Name = "Changed";
            form.ParentFlowAreaId = null;
            form.IsMain = true;

            (await _app.RefusedAsync("FlowArea.update", form)).ShouldBe("\"Game\" is already the main area. A flow works in one window.");

            FlowAreaDto saved = await SavedAsync(_map.Id);
            (saved.Name, saved.ParentFlowAreaId).ShouldBe(("Map", _window.Id));
        }

        [Fact]
        public async Task An_area_with_others_inside_it_cannot_go_inside_one()
        {
            int shopId = await _app.CallAsync<int>("FlowArea.create", new FlowAreaDto { FlowId = _flowId, Name = "Shop" });
            FlowAreaDto form = await SavedAsync(_window.Id);
            form.IsMain = false;
            form.ParentFlowAreaId = shopId;

            (await _app.RefusedAsync("FlowArea.update", form)).ShouldBe("Other areas sit inside this one, so it cannot go inside another. Areas go one level deep.");
        }

        [Fact]
        public async Task An_area_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowArea.update", new FlowAreaDto { Id = 99, FlowId = _flowId, Name = "Map" })).ShouldBe("Entity doesnt exist in the Database!");
        }

        private async Task<FlowAreaDto> SavedAsync(int id)
        {
            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", _flowId);

            return flow.FlowAreas.Single(x => x.Id == id);
        }
    }
}
