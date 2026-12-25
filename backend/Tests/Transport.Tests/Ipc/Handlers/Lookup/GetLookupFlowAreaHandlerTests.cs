using System.Text.Json;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The areas a step, a location or another area can be in.</summary>
    public sealed class GetLookupFlowAreaHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowArea _game = new FlowArea { Name = "Game", Type = FlowAreaTypeEnum.APPLICATION, ScalesWith = ScalesWithEnum.AREA };
        private readonly FlowArea _map;
        private readonly FlowArea _screen = new FlowArea { Name = "Screen", Type = FlowAreaTypeEnum.MONITOR };
        private readonly int _flowId;

        public GetLookupFlowAreaHandlerTests()
        {
            _map = new FlowArea { Name = "Map", ParentFlowArea = _game };
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [_screen, _map, _game] });
            _app.Database.SaveFlow(new Flow { Name = "Another", FlowAreas = [new FlowArea { Name = "Elsewhere" }] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task<List<string>> NamesAsync(LookupRequestDto request)
        {
            request.FlowId = _flowId;

            return (await _app.CallAsync<LookupResponseDto>("Lookup.flowArea", request)).Data.Select(x => x.Label).ToList();
        }

        // A location inside one is measured in what it scales with: its own, its parent's, else the monitor's scale.
        [Fact]
        public async Task The_flows_areas_come_by_name_with_their_type_and_what_they_scale_with()
        {
            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.flowArea", new LookupRequestDto { FlowId = _flowId });

            response.Data.Select(x => (x.Value, x.Label, x.Description, ScalesWith(x))).ShouldBe([
                ($"{_game.Id}", "Game", "APPLICATION", "AREA"),
                ($"{_map.Id}", "Map", "CUSTOM", "AREA"),
                ($"{_screen.Id}", "Screen", "MONITOR", "DPI"),
            ]);
            response.TotalRecords.ShouldBe(3);
        }

        [Fact]
        public async Task A_form_narrows_them_to_what_it_can_use()
        {
            (await NamesAsync(new LookupRequestDto { FlowAreaType = FlowAreaTypeEnum.APPLICATION })).ShouldBe(["Game"]);
            (await NamesAsync(new LookupRequestDto { OnlyRoots = true })).ShouldBe(["Game", "Screen"]);
            (await NamesAsync(new LookupRequestDto { ExcludedIds = [_game.Id, _screen.Id] })).ShouldBe(["Map"]);
        }

        [Theory]
        [InlineData("cre", new[] { "Screen" })]
        [InlineData("GAM", new[] { "Game" })]
        [InlineData("χάρ", new[] { "ΧΆΡΤΗΣ" })]
        [InlineData(" ", new[] { "Game", "Map", "Screen", "ΧΆΡΤΗΣ" })]
        [InlineData("elsewhere", new string[0])]
        public async Task What_is_typed_narrows_them_in_capitals_or_not(string typed, string[] names)
        {
            using (AppDbContext db = _app.Database.CreateDbContext())
            {
                db.FlowAreas.Add(new FlowArea { FlowId = _flowId, Name = "ΧΆΡΤΗΣ" });
                db.SaveChanges();
            }

            (await NamesAsync(new LookupRequestDto { SearchText = typed })).ShouldBe(names);
        }

        [Fact]
        public async Task Without_a_flow_there_are_none()
        {
            (await _app.CallAsync<LookupResponseDto>("Lookup.flowArea", new LookupRequestDto())).Data.ShouldBeEmpty();
        }

        private static string? ScalesWith(LookupItemDto item)
        {
            JsonElement extra = (JsonElement)item.ExtraData.ShouldNotBeNull();

            return extra.GetProperty("scalesWith").GetString();
        }
    }
}
