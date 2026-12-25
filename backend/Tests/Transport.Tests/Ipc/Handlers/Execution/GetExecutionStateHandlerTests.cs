using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What the engine is doing, asked as a page opens.</summary>
    public sealed class GetExecutionStateHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_says_what_is_executing_and_that_it_ended()
        {
            (await _app.CallAsync<ExecutionStateDto>("Execution.getState")).IsExecuting.ShouldBeFalse();

            int executionId = await _app.StartWaitingAsync();
            ExecutionStateDto going = await _app.CallAsync<ExecutionStateDto>("Execution.getState");
            await _app.StopExecutionAsync();
            ExecutionStateDto ended = await _app.CallAsync<ExecutionStateDto>("Execution.getState");

            (going.State, going.IsExecuting, going.ExecutionId).ShouldBe((EngineStateEnum.EXECUTING, true, executionId));
            (ended.State, ended.IsExecuting, ended.ExecutionId).ShouldBe((EngineStateEnum.FINISHED, false, executionId));
        }
    }
}
