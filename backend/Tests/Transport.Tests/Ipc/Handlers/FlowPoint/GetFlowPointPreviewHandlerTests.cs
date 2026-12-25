using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Where a saved location is on the screen now.</summary>
    public sealed class GetFlowPointPreviewHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_location_in_an_area_is_told_from_the_screens_corner()
        {
            FlowArea map = new FlowArea { Name = "Map", LocationX = 100, LocationY = 200, Width = 50, Height = 50 };
            FlowPoint chest = new FlowPoint { Name = "Chest", FlowArea = map, LocationX = 7, LocationY = 9 };
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [map], FlowPoints = [chest] });

            ScreenPointDto point = await _app.CallAsync<ScreenPointDto>("FlowPoint.getPreview", chest.Id);

            (point.X, point.Y).ShouldBe((107, 209));
        }

        [Fact]
        public async Task A_location_that_cannot_be_worked_out_says_why()
        {
            FlowArea window = new FlowArea { Name = "Game", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "game" };
            FlowPoint chest = new FlowPoint { Name = "Chest", FlowArea = window };
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [window], FlowPoints = [chest] });

            (await _app.RefusedAsync("FlowPoint.getPreview", chest.Id)).ShouldBe("No window matches \"Game\".");
            (await _app.RefusedAsync("FlowPoint.getPreview", 99)).ShouldBe("The point no longer exists.");
        }
    }
}
