using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The steps a Notify step can report on from where it sits.</summary>
    public sealed class GetLookupReportedStepHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find the map" };
        private readonly FlowStep _command;
        private readonly FlowStep _failed;

        public GetLookupReportedStepHandlerTests()
        {
            FlowStep found = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = _find };
            _command = new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, Name = "Ask the server", ParentFlowStep = found };
            _failed = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, Name = "Failure", ParentFlowStep = _command };
            _app.Database.SaveFlow(new Flow { Name = "Before it" }, new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait" });
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, _find, found, _command, _failed);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task What_failed_is_offered_as_what_succeeded_is_the_nearest_first()
        {
            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.reportedStep", new LookupRequestDto { FlowStepId = _failed.Id });

            response.Data.Select(x => (x.Value, x.Label, x.Description)).ShouldBe([
                ($"{_command.Id}", "Ask the server", "SYSTEM_COMMAND · under its Failure · 1 level(s) up"),
                ($"{_find.Id}", "Find the map", "SEARCH_IMAGE · under its Success · 3 level(s) up"),
            ]);
            response.TotalRecords.ShouldBe(2);
        }

        [Fact]
        public async Task What_is_typed_or_left_out_narrows_them()
        {
            LookupRequestDto typed = new LookupRequestDto { FlowStepId = _failed.Id, SearchText = "MAP" };
            LookupRequestDto without = new LookupRequestDto { FlowStepId = _failed.Id, ExcludedIds = [_find.Id] };

            (await _app.CallAsync<LookupResponseDto>("Lookup.reportedStep", typed)).Data.Select(x => x.Label).ShouldBe(["Find the map"]);
            (await _app.CallAsync<LookupResponseDto>("Lookup.reportedStep", without)).Data.Select(x => x.Label).ShouldBe(["Ask the server"]);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(99)]
        public async Task At_the_top_of_a_flow_or_under_a_step_that_is_gone_there_are_none(int? stepId)
        {
            (await _app.CallAsync<LookupResponseDto>("Lookup.reportedStep", new LookupRequestDto { FlowStepId = stepId })).Data.ShouldBeEmpty();
        }
    }
}
