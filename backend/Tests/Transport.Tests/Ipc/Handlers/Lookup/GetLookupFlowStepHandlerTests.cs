using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The steps whose result can be read from where a step sits.</summary>
    public sealed class GetLookupFlowStepHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find the map");
        private readonly FlowStep _read;
        private readonly FlowStep _ask;
        private readonly FlowStep _inside;

        // Find the map > found > Read the title > read > Ask the server > answered > Move here
        public GetLookupFlowStepHandlerTests()
        {
            FlowStep found = Step(FlowStepTypeEnum.SUCCESS, "Success", _find);
            _read = Step(FlowStepTypeEnum.SEARCH_TEXT, "Read the title", found);
            FlowStep readIt = Step(FlowStepTypeEnum.SUCCESS, "Success", _read);
            _ask = Step(FlowStepTypeEnum.SYSTEM_COMMAND, "Ask the server", readIt);
            _inside = Step(FlowStepTypeEnum.SUCCESS, "Success", _ask);
            _app.Database.SaveFlow(new Flow { Name = "Before it" }, new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait" });
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, _find, found, _read, readIt, _ask, _inside);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task<List<(string Label, string? Description)>> OfferedAsync(LookupRequestDto request)
        {
            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.flowStep", request);
            response.TotalRecords.ShouldBe(response.Data.Count);

            return response.Data.Select(x => (x.Label, x.Description)).ToList();
        }

        // A new step has no row yet, so the form asks by the step it goes into.
        [Fact]
        public async Task Only_what_gives_the_kind_of_result_wanted_is_offered_the_nearest_first()
        {
            List<(string Label, string? Description)> places = await OfferedAsync(new LookupRequestDto { FlowStepId = _inside.Id });
            List<(string Label, string? Description)> values = await OfferedAsync(new LookupRequestDto { FlowStepId = _inside.Id, ResultKind = StepResultKindEnum.VALUE });

            places.ShouldBe([("Read the title", "SEARCH_TEXT · 3 level(s) up"), ("Find the map", "SEARCH_IMAGE · 5 level(s) up")]);
            values.ShouldBe([("Ask the server", "SYSTEM_COMMAND · 1 level(s) up"), ("Read the title", "SEARCH_TEXT · 3 level(s) up")]);
        }

        [Fact]
        public async Task What_is_typed_or_left_out_narrows_them()
        {
            (await OfferedAsync(new LookupRequestDto { FlowStepId = _inside.Id, SearchText = "MAP" })).Select(x => x.Label).ShouldBe(["Find the map"]);
            (await OfferedAsync(new LookupRequestDto { FlowStepId = _inside.Id, ExcludedIds = [_find.Id] })).Select(x => x.Label).ShouldBe(["Read the title"]);
        }

        // It found nothing on the way down.
        [Fact]
        public async Task A_step_where_a_search_failed_is_not_offered_that_search()
        {
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            FlowStep missed = Step(FlowStepTypeEnum.FAILURE, "Failure", find);
            _app.Database.SaveFlow(new Flow { Name = "Another" }, find, missed);

            (await OfferedAsync(new LookupRequestDto { FlowStepId = missed.Id })).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_search_that_waits_until_it_finds_nothing_is_not_offered()
        {
            FlowStep gone = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Spinner gone");
            gone.SearchMode = SearchModeEnum.WAIT_UNTIL_NOT_FOUND;
            FlowStep success = Step(FlowStepTypeEnum.SUCCESS, "Success", gone);
            _app.Database.SaveFlow(new Flow { Name = "Another" }, gone, success);

            (await OfferedAsync(new LookupRequestDto { FlowStepId = success.Id })).ShouldBeEmpty();
        }

        [Theory]
        [InlineData(null)]
        [InlineData(99)]
        public async Task At_the_top_of_a_flow_or_under_a_step_that_is_gone_there_are_none(int? stepId)
        {
            (await OfferedAsync(new LookupRequestDto { FlowStepId = stepId })).ShouldBeEmpty();
        }

        private static FlowStep Step(FlowStepTypeEnum type, string name, FlowStep? parent = null)
        {
            return new FlowStep { FlowStepType = type, Name = name, ParentFlowStep = parent };
        }
    }
}
