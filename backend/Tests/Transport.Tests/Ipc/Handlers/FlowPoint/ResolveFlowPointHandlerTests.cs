using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Test button of a location's form, before it is saved.</summary>
    public sealed class ResolveFlowPointHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowArea _map = new FlowArea { Name = "Map", LocationX = 100, LocationY = 200, Width = 50, Height = 80 };

        public ResolveFlowPointHandlerTests()
        {
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [_map] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_form_is_worked_out_as_it_stands()
        {
            FlowPointDto onScreen = new FlowPointDto { LocationX = 7, LocationY = 9 };
            FlowPointDto inMap = new FlowPointDto { FlowAreaId = _map.Id, LocationX = 7, LocationY = 9 };
            FlowPointDto partOfMap = new FlowPointDto { FlowAreaId = _map.Id, OffsetMode = AreaSizingModeEnum.RATIO, RatioX = 0.5f, RatioY = 0.25f };

            (await ResolveAsync(onScreen)).ShouldBe((7, 9));
            (await ResolveAsync(inMap)).ShouldBe((107, 209));
            (await ResolveAsync(partOfMap)).ShouldBe((125, 220));
        }

        [Fact]
        public async Task An_area_that_is_not_saved_yet_says_so()
        {
            (await _app.RefusedAsync("FlowPoint.resolve", new FlowPointDto { FlowAreaId = 99 })).ShouldBe("The area it is measured from is not saved yet.");
        }

        private async Task<(int X, int Y)> ResolveAsync(FlowPointDto form)
        {
            ScreenPointDto point = await _app.CallAsync<ScreenPointDto>("FlowPoint.resolve", form);

            return (point.X, point.Y);
        }
    }
}
