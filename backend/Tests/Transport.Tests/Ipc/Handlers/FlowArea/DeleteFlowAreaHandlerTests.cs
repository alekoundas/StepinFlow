using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A deleted area. What pointed at it stays, and says what it misses.</summary>
    public sealed class DeleteFlowAreaHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task What_was_in_it_and_what_used_it_stays_without_it()
        {
            FlowArea window = new FlowArea { Name = "Game" };
            FlowArea map = new FlowArea { Name = "Map", ParentFlowArea = window };
            FlowPoint chest = new FlowPoint { Name = "Chest", FlowArea = window };
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find", FlowArea = window };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [window, map], FlowPoints = [chest] }, search);

            await _app.DoAsync("FlowArea.delete", window.Id);

            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", flowId);
            flow.FlowAreas.Select(x => (x.Name, x.ParentFlowAreaId)).ShouldBe([("Map", null)]);
            flow.FlowPoints.Select(x => (x.Name, x.FlowAreaId)).ShouldBe([("Chest", null)]);
            (await _app.CallAsync<FlowStepDto>("FlowStep.get", search.Id)).FlowAreaId.ShouldBeNull();
        }

        [Fact]
        public async Task An_area_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowArea.delete", 7)).ShouldBe("Entity doesnt exist in the Database!");
        }
    }
}
