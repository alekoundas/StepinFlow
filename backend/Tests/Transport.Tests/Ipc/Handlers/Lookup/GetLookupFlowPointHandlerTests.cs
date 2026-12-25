using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The locations a cursor or window step can go to.</summary>
    public sealed class GetLookupFlowPointHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowPoint _corner = new FlowPoint { Name = "Corner", LocationX = 5, LocationY = 7 };
        private readonly int _flowId;

        public GetLookupFlowPointHandlerTests()
        {
            FlowArea map = new FlowArea { Name = "Map" };
            FlowPoint chest = new FlowPoint { Name = "Chest", FlowArea = map, LocationX = 12, LocationY = 34 };
            FlowPoint middle = new FlowPoint { Name = "Middle", FlowArea = map, OffsetMode = AreaSizingModeEnum.RATIO, RatioX = 0.5f, RatioY = 0.125f };
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [map], FlowPoints = [middle, _corner, chest] });
            _app.Database.SaveFlow(new Flow { Name = "Another", FlowPoints = [new FlowPoint { Name = "Elsewhere" }] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_flows_locations_come_by_name_in_the_words_of_their_form()
        {
            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.flowPoint", new LookupRequestDto { FlowId = _flowId });

            response.Data.Select(x => (x.Label, x.Description)).ShouldBe([
                ("Chest", "12, 34 px in Map"),
                ("Corner", "5, 7 on screen"),
                ("Middle", "50%, 12.5% of Map"),
            ]);
            response.TotalRecords.ShouldBe(3);
        }

        [Fact]
        public async Task One_the_form_leaves_out_does_not_come()
        {
            (await LabelsAsync(new LookupRequestDto { FlowId = _flowId, ExcludedIds = [_corner.Id] })).ShouldBe(["Chest", "Middle"]);
        }

        [Theory]
        [InlineData("orn", new[] { "Corner" })]
        [InlineData("CHE", new[] { "Chest" })]
        [InlineData("γωνί", new[] { "ΓΩΝΊΑ" })]
        [InlineData(" ", new[] { "Chest", "Corner", "Middle", "ΓΩΝΊΑ" })]
        [InlineData("elsewhere", new string[0])]
        public async Task What_is_typed_narrows_them_in_capitals_or_not(string typed, string[] names)
        {
            using (AppDbContext db = _app.Database.CreateDbContext())
            {
                db.FlowPoints.Add(new FlowPoint { FlowId = _flowId, Name = "ΓΩΝΊΑ" });
                db.SaveChanges();
            }

            (await LabelsAsync(new LookupRequestDto { FlowId = _flowId, SearchText = typed })).ShouldBe(names);
        }

        [Fact]
        public async Task Without_a_flow_there_are_none()
        {
            (await LabelsAsync(new LookupRequestDto())).ShouldBeEmpty();
        }

        private async Task<List<string>> LabelsAsync(LookupRequestDto request)
        {
            return (await _app.CallAsync<LookupResponseDto>("Lookup.flowPoint", request)).Data.Select(x => x.Label).ToList();
        }
    }
}
