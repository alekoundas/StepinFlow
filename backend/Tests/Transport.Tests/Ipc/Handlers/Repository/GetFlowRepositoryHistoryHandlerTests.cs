using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A flow's versions, in the editor's History view.</summary>
    public sealed class GetFlowRepositoryHistoryHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;

        public GetFlowRepositoryHistoryHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_commits_that_changed_the_flow_come_newest_first()
        {
            int login = _repository.AddFlow("Login", 100);
            int another = _repository.AddFlow("Another", 100);
            await _repository.StartAsync();
            await _repository.SetWaitAsync(login, 200);
            string slower = await _repository.CommitAsync("Slower");
            await _repository.SetWaitAsync(another, 200);
            await _repository.CommitAsync("Not this one");

            List<RepositoryCommitDto> commits = await _app.CallAsync<List<RepositoryCommitDto>>("Repository.getFlowHistory", login);

            commits.Select(x => (x.Message, x.AuthorName)).ShouldBe([("Slower", "Somebody"), ("Snapshot of 2 flows", "Somebody")]);
            commits[0].Sha.ShouldBe(slower);
        }

        [Fact]
        public async Task A_flow_that_is_gone_has_none_and_a_repository_not_made_yet_is_refused()
        {
            int flowId = _repository.AddFlow("Login", 100);

            (await _app.CallAsync<List<RepositoryCommitDto>>("Repository.getFlowHistory", 99)).ShouldBeEmpty();
            (await _app.RefusedAsync("Repository.getFlowHistory", flowId)).ShouldContain("valid Git repository");
        }
    }
}
