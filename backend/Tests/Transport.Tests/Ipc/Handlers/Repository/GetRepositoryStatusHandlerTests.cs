using Business.Repository;
using Core.Models.Dtos;
using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The branch and what is not committed yet, on every page.</summary>
    public sealed class GetRepositoryStatusHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestApp _otherPc = new TestApp();
        private readonly TestRepository _repository;

        public GetRepositoryStatusHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public async ValueTask DisposeAsync()
        {
            await _otherPc.DisposeAsync();
            await _app.DisposeAsync();
        }

        private Task<RepositoryStatusDto> StatusAsync()
        {
            return _app.CallAsync<RepositoryStatusDto>("Repository.getStatus");
        }

        [Fact]
        public async Task It_says_where_the_repository_is_and_which_flows_have_changes()
        {
            int login = _repository.AddFlow("Login", 100);
            _repository.AddFlow("Buy", 100);
            await _repository.StartAsync();

            RepositoryStatusDto clean = await StatusAsync();
            await _repository.SetWaitAsync(login, 200);
            RepositoryStatusDto changed = await StatusAsync();

            (clean.FolderPath, clean.Branch, clean.CommitCount, clean.ChangeCount, clean.RemoteUrl).ShouldBe((_repository.Folder, "main", 1, 0, null));
            clean.LastCommitAt.ShouldNotBeNull();
            clean.Flows.ShouldBeEmpty();
            changed.ChangeCount.ShouldBe(1);
            changed.Flows.Select(x => (x.FlowId, x.FlowName, x.ChangeCount)).ShouldBe([(login, "Login", 1)]);
        }

        // Nothing but the app's own background writes the file here.
        [Fact]
        public async Task A_save_shows_by_itself_once_the_saves_go_quiet()
        {
            using CancellationTokenSource closing = new CancellationTokenSource();
            FlowDto flow = new FlowDto { Name = "Login" };
            Task background = _app.Service<IGitRepositoryService>().StartBackgroundService(closing.Token);
            await _app.Broadcasts.SentAsync(x => x is RepositoryChangedDto);

            int flowId = await _app.CallAsync<int>("Flow.create", flow);
            await _app.Broadcasts.SentAsync(x => x is RepositoryChangedDto changed && changed.FlowIds.Contains(flowId));

            (await StatusAsync()).Flows.Select(x => x.FlowName).ShouldBe(["Login"]);
            await closing.CancelAsync();
            await background;
        }

        [Fact]
        public async Task It_says_how_far_the_branch_is_from_the_remote()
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

            RepositoryStatusDto before = await StatusAsync();
            await _app.CallAsync<RepositoryPullDto>("Repository.previewPull");
            RepositoryStatusDto after = await StatusAsync();
            await _app.CallAsync<RepositoryBranchDto>("Repository.createBranch", "slower");
            RepositoryStatusDto ofItsOwn = await StatusAsync();

            (before.RemoteUrl, before.IsBranchOnRemote, before.AheadCount, before.BehindCount).ShouldBe((_repository.RemoteAddress, true, 1, 0), "it has not asked the remote yet");
            (after.IsBranchOnRemote, after.AheadCount, after.BehindCount).ShouldBe((true, 1, 1));
            (ofItsOwn.Branch, ofItsOwn.IsBranchOnRemote, ofItsOwn.AheadCount).ShouldBe(("slower", false, ofItsOwn.CommitCount), "all of it is to push");
        }

        // The page asks again once the repository says it changed.
        [Fact]
        public async Task Until_the_app_has_made_the_repository_it_is_refused()
        {
            (await _app.RefusedAsync("Repository.getStatus")).ShouldContain("valid Git repository");
        }
    }
}
