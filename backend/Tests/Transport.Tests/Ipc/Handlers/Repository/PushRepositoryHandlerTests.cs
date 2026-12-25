using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Push: this branch's commits go to the remote.</summary>
    public sealed class PushRepositoryHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestApp _otherPc = new TestApp();
        private readonly TestRepository _repository;

        public PushRepositoryHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public async ValueTask DisposeAsync()
        {
            await _otherPc.DisposeAsync();
            await _app.DisposeAsync();
        }

        [Fact]
        public async Task The_commits_the_remote_does_not_have_are_sent()
        {
            int login = _repository.AddFlow("Login", 100);
            await _repository.StartAsync();
            await _repository.ShareAsync();
            await _repository.SetWaitAsync(login, 200);
            await _repository.CommitAsync("Slower");
            await _repository.SetWaitAsync(login, 300);
            await _repository.CommitAsync("Slower still");

            RepositoryPushDto pushed = await _app.CallAsync<RepositoryPushDto>("Repository.push");
            RepositoryPushDto again = await _app.CallAsync<RepositoryPushDto>("Repository.push");

            (pushed.Branch, pushed.CommitCount, again.CommitCount).ShouldBe(("main", 2, 0));
            (await _app.CallAsync<RepositoryStatusDto>("Repository.getStatus")).AheadCount.ShouldBe(0);
        }

        [Fact]
        public async Task Commits_only_the_remote_has_are_never_pushed_over()
        {
            TestRepository other = new TestRepository(_otherPc);
            int login = _repository.AddFlow("Login", 100);
            await _repository.StartAsync();
            await _repository.ShareAsync();
            await other.JoinAsync(_repository);
            await other.WriteAsync(other.AddFlow("Theirs", 100));
            await other.CommitAsync("Theirs");
            await _otherPc.CallAsync<RepositoryPushDto>("Repository.push");
            await _repository.SetWaitAsync(login, 200);
            await _repository.CommitAsync("Mine");

            (await _app.RefusedAsync("Repository.push"))
                .ShouldBe("The remote has 1 commit main does not. Pull first: it brings them, and keeps what was never pushed on a backup branch.");
        }

        [Fact]
        public async Task Without_a_remote_or_with_one_that_is_gone_it_says_so()
        {
            await _repository.StartAsync();
            (await _app.RefusedAsync("Repository.push")).ShouldBe("There is no remote yet. Connect one in Settings, Repository.");

            await _repository.ShareAsync();
            Directory.Move(_repository.RemoteFolder, _repository.RemoteFolder + ".moved");
            (await _app.RefusedAsync("Repository.push")).ShouldStartWith("The remote could not be reached: ");
        }

        [Fact]
        public async Task Until_the_app_has_made_the_repository_it_is_refused()
        {
            (await _app.RefusedAsync("Repository.push")).ShouldContain("valid Git repository");
        }
    }
}
