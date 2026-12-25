using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What a Break can leave from where it sits.</summary>
    public sealed class GetLookupBreakHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _outer = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Every hour" };
        private readonly FlowStep _inner;
        private readonly int _flowId;

        public GetLookupBreakHandlerTests()
        {
            _inner = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Every chest", ParentFlowStep = _outer };
            FlowStep beside = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Beside" };
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, _outer, _inner, beside);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_loops_around_it_come_the_nearest_first()
        {
            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.break", new LookupRequestDto { FlowId = _flowId, FlowStepId = _inner.Id });

            response.Data.Select(x => (x.Value, x.Label, x.Description)).ShouldBe([($"{_inner.Id}", "Every chest", "LOOP"), ($"{_outer.Id}", "Every hour", "LOOP")]);
            response.TotalRecords.ShouldBe(2);
        }

        [Fact]
        public async Task What_is_typed_or_left_out_narrows_them()
        {
            LookupRequestDto typed = new LookupRequestDto { FlowId = _flowId, FlowStepId = _inner.Id, SearchText = "HOUR" };
            LookupRequestDto without = new LookupRequestDto { FlowId = _flowId, FlowStepId = _inner.Id, ExcludedIds = [_outer.Id] };

            (await _app.CallAsync<LookupResponseDto>("Lookup.break", typed)).Data.Select(x => x.Label).ShouldBe(["Every hour"]);
            (await _app.CallAsync<LookupResponseDto>("Lookup.break", without)).Data.Select(x => x.Label).ShouldBe(["Every chest"]);
        }

        [Fact]
        public async Task At_the_top_of_a_flow_there_is_nothing_to_leave()
        {
            (await _app.CallAsync<LookupResponseDto>("Lookup.break", new LookupRequestDto { FlowId = _flowId })).Data.ShouldBeEmpty();
        }
    }
}
