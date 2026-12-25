using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The flows a sub-flow step can call.</summary>
    public sealed class GetLookupSubFlowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly int _claim;
        private readonly int _openMap;

        public GetLookupSubFlowHandlerTests()
        {
            FlowStep find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            FlowStep found = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = find };
            FlowStep notFound = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, Name = "Failure", ParentFlowStep = find };
            FlowStep wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", ParentFlowStep = notFound };
            _openMap = _app.Database.SaveFlow(new Flow { Name = "Open the map", IsSubFlow = true }, find, found, notFound, wait);
            _claim = _app.Database.SaveFlow(new Flow { Name = "Claim a chest", IsSubFlow = true });
            _app.Database.SaveFlow(new Flow { Name = "An ordinary flow" });
            _app.Database.SaveFlow(new Flow { Name = "On another branch", IsSubFlow = true, IsHidden = true });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_sub_flow_on_this_branch_comes_by_name_with_how_long_it_is()
        {
            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.subFlow", new LookupRequestDto());

            response.Data.Select(x => (x.Value, x.Label, x.Description)).ShouldBe([($"{_claim}", "Claim a chest", "0 step(s)"), ($"{_openMap}", "Open the map", "2 step(s)")]);
            response.TotalRecords.ShouldBe(2);
        }

        [Theory]
        [InlineData("the m", new[] { "Open the map" })]
        [InlineData("CLAIM", new[] { "Claim a chest" })]
        [InlineData("σύν", new[] { "ΣΎΝΔΕΣΗ" })]
        [InlineData(" ", new[] { "Claim a chest", "Open the map", "ΣΎΝΔΕΣΗ" })]
        [InlineData("ordinary", new string[0])]
        public async Task What_is_typed_narrows_them_in_capitals_or_not(string typed, string[] names)
        {
            _app.Database.SaveFlow(new Flow { Name = "ΣΎΝΔΕΣΗ", IsSubFlow = true });

            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.subFlow", new LookupRequestDto { SearchText = typed });

            response.Data.Select(x => x.Label).ShouldBe(names);
        }
    }
}
