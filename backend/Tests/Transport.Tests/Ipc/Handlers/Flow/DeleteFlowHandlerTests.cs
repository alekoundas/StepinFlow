using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Deleting a flow with its executions, unless an execution is using it, as its own or as a sub-flow it calls.</summary>
    public sealed class DeleteFlowHandlerTests : IAsyncDisposable
    {
        private const string IN_USE = "An execution is using this flow. Stop it, then delete the flow.";
        private const string GONE = "Entity doesnt exist in the Database!";

        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_deleted_flow_is_nowhere_in_the_app_and_neither_are_its_executions()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });
            _app.Database.SaveExecution(new Execution { FlowId = id, Status = ExecutionStatusEnum.COMPLETED });

            await _app.DoAsync("Flow.delete", id);

            (await _app.CallAsync<LazyResponseDto<FlowDto>>("Flow.getLazy", new LazyRequestDto())).Data.ShouldBeEmpty();
            (await _app.CallAsync<List<ExecutionDto>>("Execution.getList", id)).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_step_that_called_it_calls_nothing_any_more()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true });
            FlowStep call = new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Log in", SubFlowId = id };
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, call);

            await _app.DoAsync("Flow.delete", id);

            using AppDbContext db = _app.Database.CreateDbContext();
            db.FlowSteps.Single(x => x.Id == call.Id).SubFlowId.ShouldBeNull();
        }

        [Fact]
        public async Task A_flow_an_execution_is_using_stays_until_it_is_stopped()
        {
            int subFlowId = _app.Database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true }, LongWait());
            int flowId = _app.Database.SaveFlow(
                new Flow { Name = "Claim rewards" },
                new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Log in", SubFlowId = subFlowId });
            int otherId = _app.Database.SaveFlow(new Flow { Name = "Open the map" });
            await _app.CallAsync<int>("Execution.start", new ExecutionStartDto { FlowId = flowId });

            (await _app.RefusedAsync("Flow.delete", flowId)).ShouldBe(IN_USE);
            (await _app.RefusedAsync("Flow.delete", subFlowId)).ShouldBe(IN_USE);
            await _app.DoAsync("Flow.delete", otherId);

            await _app.StopExecutionAsync();
            await _app.DoAsync("Flow.delete", subFlowId);
            await _app.DoAsync("Flow.delete", flowId);
        }

        [Fact]
        public async Task A_flow_that_is_gone_is_refused()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });
            await _app.DoAsync("Flow.delete", id);

            (await _app.RefusedAsync("Flow.delete", id)).ShouldBe(GONE);
            (await _app.RefusedAsync("Flow.delete", id + 1)).ShouldBe(GONE);
        }

        private static FlowStep LongWait()
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", WaitForMilliseconds = 60_000 };
        }
    }
}
