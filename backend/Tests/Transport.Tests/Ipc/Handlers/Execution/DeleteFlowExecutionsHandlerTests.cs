using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Every execution of one flow, deleted at once.</summary>
    public sealed class DeleteFlowExecutionsHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task<List<int>> ListedAsync()
        {
            return (await _app.CallAsync<List<ExecutionFeedItemDto>>("Execution.getFeed", new ExecutionFeedRequestDto())).Select(x => x.Id).ToList();
        }

        // The engine still names its last execution after it ended, and that one goes too.
        [Fact]
        public async Task The_one_going_now_is_left_until_it_has_ended()
        {
            int going = await _app.StartWaitingAsync();
            int flowId = (await _app.CallAsync<ExecutionDto>("Execution.get", going)).FlowId;
            _app.Database.SaveExecution(new Execution { FlowId = flowId });
            _app.Database.SaveExecution(new Execution { FlowId = flowId });

            (await _app.CallAsync<int>("Execution.deleteForFlow", flowId)).ShouldBe(2);
            (await ListedAsync()).ShouldBe([going]);

            await _app.StopExecutionAsync();
            (await _app.CallAsync<int>("Execution.deleteForFlow", flowId)).ShouldBe(1);
            (await ListedAsync()).ShouldBeEmpty();
        }

        [Fact]
        public async Task Another_flows_executions_stay()
        {
            int login = _app.Database.SaveFlow(new Flow { Name = "Login" });
            int price = _app.Database.SaveFlow(new Flow { Name = "Price" });
            _app.Database.SaveExecution(new Execution { FlowId = login });
            int kept = _app.Database.SaveExecution(new Execution { FlowId = price });

            (await _app.CallAsync<int>("Execution.deleteForFlow", login)).ShouldBe(1);

            (await ListedAsync()).ShouldBe([kept]);
        }
    }
}
