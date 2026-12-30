using System.Drawing;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Test button of a text search: what is read, and whether it is what the step waits for.</summary>
    public sealed class TestSearchTextHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowArea _area = new FlowArea { Name = "Total", LocationX = 10, LocationY = 20, Width = 100, Height = 30 };

        public TestSearchTextHandlerTests()
        {
            _app.Screens.WithMonitor("DISPLAY1", new Rectangle(0, 0, 400, 300), 144, isPrimary: true);
            _app.Database.SaveFlow(new Flow { Name = "Pay", FlowAreas = [_area] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<SearchTextTestResultDto> TestAsync(FlowStepDto step)
        {
            return _app.CallAsync<SearchTextTestResultDto>("FlowStep.testSearchText", step);
        }

        // The value is narrowed first and then compared, as an execution does.
        [Theory]
        [InlineData("120", true)]
        [InlineData("121", false)]
        public async Task The_part_the_step_keeps_is_what_its_condition_is_asked_of(string expected, bool isMatch)
        {
            _app.Ocr.Reads("Total: 120 EUR");
            FlowStepDto step = new FlowStepDto
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_TEXT,
                FlowAreaId = _area.Id,
                ResultExtractPattern = @"Total: (\d+)",
                ConditionType = ConditionTypeEnum.EQUALS,
                ConditionText = expected,
            };

            SearchTextTestResultDto result = await TestAsync(step);

            (result.IsResolved, result.ErrorMessage, result.Text, result.ResultValue, result.IsMatch).ShouldBe((true, null, "Total: 120 EUR", "120", isMatch));
            _app.Screenshots.Captured.ShouldBe([new Rectangle(10, 20, 100, 30)]);
            _app.Ocr.LastDpi.ShouldBe(144);
        }

        [Fact]
        public async Task A_read_that_cannot_be_made_says_why()
        {
            (await ReasonAsync(null)).ShouldBe("Pick an area to read first.");
            (await ReasonAsync(99)).ShouldBe("The area no longer exists.");
            (await ReasonAsync(_area.Id, "greek")).ShouldBe("The Greek text reader is not downloaded. Download it in Settings, under Text recognition.");
        }

        private async Task<string?> ReasonAsync(int? areaId, string reader = "")
        {
            SearchTextTestResultDto result = await TestAsync(new FlowStepDto { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, FlowAreaId = areaId, OcrLanguage = reader });
            result.IsResolved.ShouldBeFalse();

            return result.ErrorMessage;
        }
    }
}
