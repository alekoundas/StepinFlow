using Core.Enums;
using Core.Models.Database;
using Tests.Shared;

namespace DataAccess.Tests
{
    public sealed class AbandonUnfinishedExecutionsTests : IDisposable
    {
        private static readonly DateTime NOW = new DateTime(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc);

        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        private int SavedExecution(ExecutionStatusEnum status, int stepCount, int keptSteps)
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Looping" });
            ExecutionStep[] steps = Enumerable.Range(0, keptSteps).Select(x => new ExecutionStep { Name = "Wait", FlowStepType = FlowStepTypeEnum.WAIT }).ToArray();

            return _database.SaveExecution(new Execution { FlowId = flowId, Status = status, StepCount = stepCount }, steps);
        }

        private Execution Saved(int id)
        {
            using AppDbContext db = _database.CreateDbContext();
            return db.Executions.Single(x => x.Id == id);
        }

        [Fact]
        public async Task One_still_running_is_abandoned_with_the_steps_its_history_kept()
        {
            int id = SavedExecution(ExecutionStatusEnum.RUNNING, 0, 3);

            using (AppDbContext db = _database.CreateDbContext())
                await AppDbContextInitialize.AbandonUnfinishedExecutionsAsync(db, new FixedTimeProvider());

            Execution execution = Saved(id);
            execution.Status.ShouldBe(ExecutionStatusEnum.ABANDONED);
            execution.StepCount.ShouldBe(3);
            execution.CompletedAt.ShouldBe(NOW);
        }

        [Fact]
        public async Task One_that_ended_is_left_as_it_was()
        {
            int id = SavedExecution(ExecutionStatusEnum.STOPPED, 7, 2);

            using (AppDbContext db = _database.CreateDbContext())
                await AppDbContextInitialize.AbandonUnfinishedExecutionsAsync(db, new FixedTimeProvider());

            Execution execution = Saved(id);
            execution.Status.ShouldBe(ExecutionStatusEnum.STOPPED);
            execution.StepCount.ShouldBe(7);
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class FixedTimeProvider : TimeProvider
        {
            public override DateTimeOffset GetUtcNow()
            {
                return new DateTimeOffset(NOW);
            }
        }
    }
}
