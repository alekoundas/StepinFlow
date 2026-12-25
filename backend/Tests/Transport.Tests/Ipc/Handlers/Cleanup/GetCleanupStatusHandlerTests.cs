using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The cleanup card on Home.</summary>
    public sealed class GetCleanupStatusHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_counts_what_was_deleted_and_shows_no_progress_while_none_is_going()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });
            _app.Database.SaveExecution(new Execution { FlowId = flowId, Status = ExecutionStatusEnum.COMPLETED }, new ExecutionStep { Name = "Wait" });
            _app.Database.SaveExecution(new Execution { FlowId = flowId, Status = ExecutionStatusEnum.COMPLETED }, new ExecutionStep { Name = "Wait" });
            _app.Database.SaveFlow(new Flow { Name = "Old", IsDeleted = true, IsHidden = true });
            await _app.CallAsync<int>("Execution.deleteForFlow", flowId);

            CleanupStatusDto status = await _app.CallAsync<CleanupStatusDto>("Cleanup.getStatus");

            (status.ExecutionCount, status.FlowCount, status.IsWorthCleaning, status.Progress).ShouldBe((2, 1, false, null));
            status.Bytes.ShouldBeGreaterThan(0);
        }
    }
}
