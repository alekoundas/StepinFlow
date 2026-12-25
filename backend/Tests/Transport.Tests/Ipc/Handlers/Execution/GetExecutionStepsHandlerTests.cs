using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The rows an execution's page let go of, read back as it is scrolled.</summary>
    public sealed class GetExecutionStepsHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly int _flowId;

        public GetExecutionStepsHandlerTests()
        {
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Looping" });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // Saved the newest first, so the order they come back in is the handler's.
        private int ExecutionOf(int stepCount)
        {
            int executionId = _app.Database.SaveExecution(new Execution { FlowId = _flowId });

            using AppDbContext db = _app.Database.CreateDbContext();
            for (int sequence = stepCount - 1; sequence >= 0; sequence--)
                db.ExecutionSteps.Add(new ExecutionStep { ExecutionId = executionId, Sequence = sequence, Name = $"Step {sequence}" });

            db.SaveChanges();
            return executionId;
        }

        private async Task<List<string>> NamesAsync(int executionId, int first, int last)
        {
            ExecutionStepRangeDto range = new ExecutionStepRangeDto { ExecutionId = executionId, FirstSequence = first, LastSequence = last };

            return (await _app.CallAsync<List<ExecutionStepDto>>("Execution.getSteps", range)).Select(x => x.Name).ToList();
        }

        [Fact]
        public async Task The_steps_between_two_sequences_come_oldest_first_with_both_ends()
        {
            int executionId = ExecutionOf(10);
            ExecutionOf(10);

            (await NamesAsync(executionId, 3, 6)).ShouldBe(["Step 3", "Step 4", "Step 5", "Step 6"]);
        }

        // A live execution writes in batches, so the newest steps may not be there yet.
        [Fact]
        public async Task Steps_not_written_yet_are_simply_missing()
        {
            (await NamesAsync(ExecutionOf(3), 1, 50)).ShouldBe(["Step 1", "Step 2"]);
        }

        [Fact]
        public async Task A_score_json_cannot_carry_is_left_out()
        {
            int executionId = _app.Database.SaveExecution(new Execution { FlowId = _flowId }, new ExecutionStep { Name = "Find", BestScore = float.NegativeInfinity });

            List<ExecutionStepDto> steps = await _app.CallAsync<List<ExecutionStepDto>>("Execution.getSteps", new ExecutionStepRangeDto { ExecutionId = executionId });

            steps.ShouldHaveSingleItem().BestScore.ShouldBeNull();
        }

        [Fact]
        public async Task A_deleted_executions_steps_do_not_come()
        {
            int executionId = ExecutionOf(3);
            await _app.DoAsync("Execution.delete", executionId);

            (await NamesAsync(executionId, 0, 2)).ShouldBeEmpty();
        }
    }
}
