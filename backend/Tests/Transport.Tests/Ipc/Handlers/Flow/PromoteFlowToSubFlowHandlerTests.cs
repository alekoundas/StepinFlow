using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A flow made one that others can call.</summary>
    public sealed class PromoteFlowToSubFlowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task It_is_a_sub_flow_from_then_on(bool wasSubFlow)
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in", Description = "Signs in.", IsSubFlow = wasSubFlow });

            await _app.DoAsync("Flow.promoteToSubFlow", id);

            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", id);
            (flow.IsSubFlow, flow.Name, flow.Description).ShouldBe((true, "Log in", "Signs in."));
        }

        [Fact]
        public async Task A_flow_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("Flow.promoteToSubFlow", 7)).ShouldBe("That flow no longer exists.");
        }
    }
}
