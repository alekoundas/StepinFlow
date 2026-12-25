using System.Drawing;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Preview button of an area: where it is now, and a picture of it. Each kind of area is the resolver's to test.</summary>
    public sealed class GetFlowAreaPreviewHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowArea _window = new FlowArea { Name = "Game", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "game", ScalesWith = ScalesWithEnum.AREA };
        private readonly FlowArea _map;

        public GetFlowAreaPreviewHandlerTests()
        {
            _map = new FlowArea { Name = "Map", ParentFlowArea = _window, LocationX = 10, LocationY = 20, Width = 30, Height = 40 };
            _app.Screens.WithMonitor("DISPLAY1", new Rectangle(0, 0, 1920, 1080), 144, isPrimary: true);
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [_window, _map] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_preview_is_a_picture_of_the_area_where_it_is_now()
        {
            _app.Windows.With(new WindowHandle(1), "game", inside: new Rectangle(100, 200, 640, 360));

            FlowAreaPreviewDto preview = await _app.CallAsync<FlowAreaPreviewDto>("FlowArea.getPreview", _map.Id);

            (preview.IsResolved, preview.ErrorMessage).ShouldBe((true, null));
            (preview.LocationX, preview.LocationY, preview.Width, preview.Height, preview.Dpi).ShouldBe((110, 220, 30, 40, 144));
            (preview.ScalingAreaWidth, preview.ScalingAreaHeight).ShouldBe((640, 360), "the game it is part of");
            _app.Screenshots.Captured.ShouldBe([new Rectangle(110, 220, 30, 40)]);
            preview.Screenshot.ShouldNotBeNull().Take(2).ShouldBe(new byte[] { 0xFF, 0xD8 }, "a JPEG");
        }

        [Fact]
        public async Task An_area_that_is_not_on_screen_says_why()
        {
            FlowAreaPreviewDto preview = await _app.CallAsync<FlowAreaPreviewDto>("FlowArea.getPreview", _map.Id);

            (preview.IsResolved, preview.ErrorMessage, preview.Screenshot).ShouldBe((false, "No window matches \"Game\".", null));
            _app.Screenshots.Captured.ShouldBeEmpty();
        }

        [Fact]
        public async Task An_area_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowArea.getPreview", 99)).ShouldBe("Entity doesnt exist in the Database!");
        }
    }
}
