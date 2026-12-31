using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The past executions of one flow.</summary>
    public sealed class GetExecutionListHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_newest_come_first_without_their_steps_or_their_script()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });
            int another = _app.Database.SaveFlow(new Flow { Name = "Another" });
            Execution kept = new Execution { FlowId = flowId };
            FormFields.ChangeAll(kept);
            kept.IsDeleted = false;
            int first = _app.Database.SaveExecution(kept, new ExecutionStep { Name = "Wait" });
            int deleted = _app.Database.SaveExecution(new Execution { FlowId = flowId });
            int last = _app.Database.SaveExecution(new Execution { FlowId = flowId });
            _app.Database.SaveExecution(new Execution { FlowId = another });
            await _app.DoAsync("Execution.delete", deleted);

            List<ExecutionDto> executions = await _app.CallAsync<List<ExecutionDto>>("Execution.getList", flowId);

            executions.Select(x => x.Id).ShouldBe([last, first]);
            FormFields.Of(executions[1], "Script").ShouldBeSubsetOf(FormFields.Of(kept));
            executions.ShouldAllBe(x => x.Script == null && !x.ExecutionSteps.Any());
        }

        [Fact]
        public async Task Only_the_last_fifty_come()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });
            List<int> ids = Enumerable.Range(0, 51).Select(_ => _app.Database.SaveExecution(new Execution { FlowId = flowId })).ToList();

            List<ExecutionDto> executions = await _app.CallAsync<List<ExecutionDto>>("Execution.getList", flowId);

            executions.Select(x => x.Id).ShouldBe(ids.Skip(1).Reverse());
        }
    }
}
