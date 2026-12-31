using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>One execution with its steps, as its page opens.</summary>
    public sealed class GetExecutionHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly int _flowId;

        public GetExecutionHandlerTests()
        {
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // The last step is saved first, so the order they come back in is the handler's.
        [Fact]
        public async Task Everything_kept_of_it_comes_with_its_steps_in_order()
        {
            Execution kept = new Execution { FlowId = _flowId };
            FormFields.ChangeAll(kept);
            kept.IsDeleted = false;
            ExecutionStep last = new ExecutionStep { ExecutionId = _app.Database.SaveExecution(kept) };
            FormFields.ChangeAll(last);
            last.Sequence = 1;
            using (AppDbContext db = _app.Database.CreateDbContext())
            {
                db.ExecutionSteps.AddRange(last, new ExecutionStep { ExecutionId = kept.Id, Sequence = 0 });
                db.SaveChanges();
            }

            ExecutionDto execution = await _app.CallAsync<ExecutionDto>("Execution.get", kept.Id);

            FormFields.Of(execution).ShouldBeSubsetOf(FormFields.Of(kept));
            execution.ExecutionSteps.Select(x => x.Sequence).ShouldBe([0, 1]);
            FormFields.Of(execution.ExecutionSteps.Last()).ShouldBeSubsetOf(FormFields.Of(last));
        }

        // Json has no infinity, and one of them would fail the whole answer.
        [Fact]
        public async Task A_score_json_cannot_carry_is_left_out()
        {
            int id = _app.Database.SaveExecution(new Execution { FlowId = _flowId }, new ExecutionStep { Name = "Find", BestScore = float.PositiveInfinity }, new ExecutionStep { Name = "Find", Sequence = 1, BestScore = 0.5f });

            (await _app.CallAsync<ExecutionDto>("Execution.get", id)).ExecutionSteps.Select(x => x.BestScore).ShouldBe([null, 0.5f]);
        }

        [Fact]
        public async Task One_that_was_deleted_or_never_was_is_refused()
        {
            int id = _app.Database.SaveExecution(new Execution { FlowId = _flowId });
            await _app.DoAsync("Execution.delete", id);

            (await _app.RefusedAsync("Execution.get", id)).ShouldBe("That execution no longer exists.");
            (await _app.RefusedAsync("Execution.get", 99)).ShouldBe("That execution no longer exists.");
        }
    }
}
