using Core.Models.Dtos.FlowScript;
using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Discard: a flow goes back to the last commit.</summary>
    public sealed class DiscardFlowChangesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;

        public DiscardFlowChangesHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_flow_is_as_it_was_committed_and_nothing_is_left_to_commit()
        {
            int login = _repository.AddFlow("Login", 100);
            await _repository.StartAsync();
            await _repository.SetWaitAsync(login, 200);

            FlowScriptImportResultDto result = await _app.CallAsync<FlowScriptImportResultDto>("Repository.discard", login);

            (result.IsSuccess, result.FlowId, result.StepCount).ShouldBe((true, login, 1));
            (await _repository.WaitOfAsync(login)).ShouldBe(100);
            (await _app.CallAsync<RepositoryStatusDto>("Repository.getStatus")).ChangeCount.ShouldBe(0);
        }

        [Fact]
        public async Task A_flow_never_committed_stays_as_it_is()
        {
            int login = _repository.AddFlow("Login", 100);
            (await _app.RefusedAsync("Repository.discard", login)).ShouldContain("valid Git repository");
            await _repository.StartAsync();
            int buy = _repository.AddFlow("Buy", 300);
            await _repository.WriteAsync(buy);

            (await _app.RefusedAsync("Repository.discard", buy)).ShouldBe("This flow has never been committed, so there is nothing to go back to.");

            (await _repository.WaitOfAsync(buy)).ShouldBe(300);
        }
    }
}
