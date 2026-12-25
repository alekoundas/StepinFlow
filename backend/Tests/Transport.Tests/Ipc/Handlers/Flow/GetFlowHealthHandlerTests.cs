using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The counts behind the Flows list's badges and Home's Needs attention.</summary>
    public sealed class GetFlowHealthHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<List<FlowHealthDto>> HealthAsync(params int[] flowIds)
        {
            return _app.CallAsync<List<FlowHealthDto>>("Flow.getHealth", new FlowHealthRequestDto { FlowIds = flowIds.ToList() });
        }

        [Fact]
        public async Task A_flow_comes_with_its_name_and_whether_it_is_a_sub_flow()
        {
            _app.Database.SaveFlow(new Flow { Name = "Invoices" });
            _app.Database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true });

            List<FlowHealthDto> health = await HealthAsync();

            health.Select(x => (x.FlowName, x.IsSubFlow)).ShouldBe([("Invoices", false), ("Log in", true)], ignoreOrder: true);
        }

        [Fact]
        public async Task A_flow_the_branch_hid_is_left_out()
        {
            _app.Database.SaveFlow(new Flow { Name = "Invoices" });
            _app.Database.SaveFlow(new Flow { Name = "Gone", IsHidden = true });

            (await HealthAsync()).Select(x => x.FlowName).ShouldBe(["Invoices"]);
        }

        [Fact]
        public async Task Only_the_flows_asked_for_are_counted()
        {
            _app.Database.SaveFlow(new Flow { Name = "Invoices" });
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in" });

            (await HealthAsync(id)).Select(x => x.FlowId).ShouldBe([id]);
        }

        // A Move with nowhere to go is an error, until it is disabled.
        [Fact]
        public async Task A_flows_issues_are_counted_and_a_disabled_steps_are_not()
        {
            int emptyId = _app.Database.SaveFlow(new Flow { Name = "Empty" });
            int brokenId = _app.Database.SaveFlow(new Flow { Name = "Broken" }, new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move" });
            int parkedId = _app.Database.SaveFlow(
                new Flow { Name = "Parked" },
                new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move", IsDisabled = true },
                new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Pause", WaitForMilliseconds = 100 });

            List<FlowHealthDto> health = await HealthAsync();

            health.Select(x => (x.FlowId, x.ErrorCount, x.WarningCount)).ShouldBe([(emptyId, 1, 0), (brokenId, 1, 0), (parkedId, 0, 0)], ignoreOrder: true);
        }

        [Fact]
        public async Task No_flows_is_an_empty_answer()
        {
            (await HealthAsync()).ShouldBeEmpty();
        }
    }
}
