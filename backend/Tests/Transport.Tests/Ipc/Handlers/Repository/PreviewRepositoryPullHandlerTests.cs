using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What a pull would bring and what it would set aside, before it is agreed to.</summary>
    public sealed class PreviewRepositoryPullHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestApp _otherPc = new TestApp();
        private readonly TestRepository _repository;

        public PreviewRepositoryPullHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public async ValueTask DisposeAsync()
        {
            await _otherPc.DisposeAsync();
            await _app.DisposeAsync();
        }

        [Fact]
        public async Task Both_sides_commits_are_listed_and_nothing_changes()
        {
            TestRepository other = new TestRepository(_otherPc);
            int login = _repository.AddFlow("Login", 100);
            await _repository.StartAsync();
            await _repository.ShareAsync();
            await other.JoinAsync(_repository);
            await other.WriteAsync(other.AddFlow("Theirs", 100));
            string theirs = await other.CommitAsync("Theirs");
            await _otherPc.CallAsync<RepositoryPushDto>("Repository.push");
            await _repository.SetWaitAsync(login, 200);
            await _repository.CommitAsync("Mine");

            RepositoryPullDto pull = await _app.CallAsync<RepositoryPullDto>("Repository.previewPull");

            (pull.Branch, pull.RemoteSha).ShouldBe(("main", theirs));
            pull.Incoming.Select(x => x.Message).ShouldBe(["Theirs"]);
            pull.Dropped.Select(x => x.Message).ShouldBe(["Mine"]);
            (await _repository.FlowsAsync()).ShouldBe(["Login"]);
            (await _app.CallAsync<RepositoryStatusDto>("Repository.getStatus")).BehindCount.ShouldBe(1);
        }

        [Fact]
        public async Task Without_a_remote_or_the_branch_there_it_says_so()
        {
            await _repository.StartAsync();
            (await _app.RefusedAsync("Repository.previewPull")).ShouldBe("There is no remote yet. Connect one in Settings, Repository.");

            await _repository.ShareAsync();
            await _app.CallAsync<RepositoryBranchDto>("Repository.createBranch", "mine");
            (await _app.RefusedAsync("Repository.previewPull")).ShouldBe("The remote has no branch mine yet. Push sends it.");
        }

        [Fact]
        public async Task Until_the_app_has_made_the_repository_it_is_refused()
        {
            (await _app.RefusedAsync("Repository.previewPull")).ShouldContain("valid Git repository");
        }
    }
}
