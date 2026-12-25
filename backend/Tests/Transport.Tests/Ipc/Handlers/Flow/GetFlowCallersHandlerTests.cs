using System.Globalization;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The flows that call a sub-flow, shown on it.</summary>
    public sealed class GetFlowCallersHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_flow_that_calls_it_comes_once_by_name_and_says_what_it_is()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true });
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop" };
            int openId = _app.Database.SaveFlow(new Flow { Name = "Open the map" }, loop, Call(id, loop), Call(id));
            int claimId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", IsSubFlow = true }, Call(id));
            _app.Database.SaveFlow(new Flow { Name = "On another branch", IsHidden = true }, Call(id));
            _app.Database.SaveFlow(new Flow { Name = "Calls nothing" });

            List<LookupItemDto> callers = await _app.CallAsync<List<LookupItemDto>>("Flow.getCallers", id);

            callers.Select(x => (x.Value, x.Label, x.Description)).ShouldBe([
                (claimId.ToString(CultureInfo.InvariantCulture), "Claim rewards", "sub-flow"),
                (openId.ToString(CultureInfo.InvariantCulture), "Open the map", "flow"),
            ]);
        }

        [Fact]
        public async Task A_flow_nothing_calls_has_none()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true });

            (await _app.CallAsync<List<LookupItemDto>>("Flow.getCallers", id)).ShouldBeEmpty();
        }

        private static FlowStep Call(int subFlowId, FlowStep? parent = null)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Log in", SubFlowId = subFlowId, ParentFlowStep = parent };
        }
    }
}
