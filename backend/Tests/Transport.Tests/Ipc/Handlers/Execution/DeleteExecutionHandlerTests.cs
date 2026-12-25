using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>One execution deleted from the page. What it takes with it goes with the cleanup.</summary>
    public sealed class DeleteExecutionHandlerTests : IAsyncDisposable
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

        // The cleanup would take the rows it is writing.
        [Fact]
        public async Task The_one_going_now_is_refused_until_it_has_ended()
        {
            int going = await _app.StartWaitingAsync();
            (await _app.RefusedAsync("Execution.delete", going)).ShouldBe("This execution is still going. Stop it, then delete it.");
            (await ListedAsync()).ShouldBe([going]);

            await _app.StopExecutionAsync();
            await _app.DoAsync("Execution.delete", going);
            (await ListedAsync()).ShouldBeEmpty();
        }

        [Fact]
        public async Task Another_one_can_be_deleted_meanwhile()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Login" });
            int old = _app.Database.SaveExecution(new Execution { FlowId = flowId, Status = ExecutionStatusEnum.FAILED });
            int going = await _app.StartWaitingAsync();

            await _app.DoAsync("Execution.delete", old);

            (await ListedAsync()).ShouldBe([going]);
        }

        [Fact]
        public async Task One_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("Execution.delete", 99)).ShouldBe("That execution is not there any more.");
        }
    }
}
