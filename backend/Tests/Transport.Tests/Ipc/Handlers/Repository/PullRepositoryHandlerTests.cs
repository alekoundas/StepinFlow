using Core.Enums;
using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Pull: the flows become what another PC sent.</summary>
    public sealed class PullRepositoryHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestApp _otherPc = new TestApp();
        private readonly TestRepository _repository;
        private readonly TestRepository _other;
        private readonly int _login;

        public PullRepositoryHandlerTests()
        {
            _repository = new TestRepository(_app);
            _other = new TestRepository(_otherPc);
            _login = _repository.AddFlow("Login", 100);
        }

        public async ValueTask DisposeAsync()
        {
            await _otherPc.DisposeAsync();
            await _app.DisposeAsync();
        }

        // Another PC sends a commit this one does not have yet.
        private async Task<string> SharedAsync()
        {
            await _repository.StartAsync();
            await _repository.ShareAsync();
            await _other.JoinAsync(_repository);

            return await TheirsAsync("Theirs");
        }

        private async Task<string> TheirsAsync(string flow)
        {
            await _other.WriteAsync(_other.AddFlow(flow, 100));
            string sha = await _other.CommitAsync(flow);
            await _otherPc.CallAsync<RepositoryPushDto>("Repository.push");

            return sha;
        }

        [Fact]
        public async Task The_flows_another_PC_sent_are_here()
        {
            string theirs = await SharedAsync();
            await _app.CallAsync<RepositoryPullDto>("Repository.previewPull");

            RepositoryBranchSwitchDto pulled = await _app.CallAsync<RepositoryBranchSwitchDto>("Repository.pull", theirs);

            (pulled.Branch, pulled.BackupBranch).ShouldBe(("main", null));
            pulled.Flows.Select(x => (x.Name, x.Change, x.IsDone)).ShouldBe([("Theirs", GitChangeKindEnum.ADDED, true)]);
            (await _repository.FlowsAsync()).ShouldBe(["Login", "Theirs"], ignoreOrder: true);
        }

        [Fact]
        public async Task What_was_never_pushed_is_kept_on_a_branch_of_its_own()
        {
            string theirs = await SharedAsync();
            await _repository.SetWaitAsync(_login, 200);
            await _repository.CommitAsync("Mine");
            await _app.CallAsync<RepositoryPullDto>("Repository.previewPull");

            RepositoryBranchSwitchDto pulled = await _app.CallAsync<RepositoryBranchSwitchDto>("Repository.pull", theirs);
            int afterPull = await _repository.WaitOfAsync(_login);
            await _app.CallAsync<RepositoryBranchSwitchDto>("Repository.switchBranch", pulled.BackupBranch.ShouldNotBeNull());

            pulled.BackupBranch.ShouldStartWith("backup/");
            afterPull.ShouldBe(100);
            (await _repository.WaitOfAsync(_login)).ShouldBe(200);
        }

        // What was agreed to was read against another commit.
        [Fact]
        public async Task A_remote_that_moved_since_it_was_shown_is_refused()
        {
            string theirs = await SharedAsync();
            await TheirsAsync("Later");
            await _app.CallAsync<RepositoryPullDto>("Repository.previewPull");

            (await _app.RefusedAsync("Repository.pull", theirs)).ShouldBe("The remote has moved since. Pull again to see what it brings now.");
        }

        [Fact]
        public async Task What_is_not_committed_or_a_flow_executing_refuses_it()
        {
            string theirs = await SharedAsync();
            await _repository.SetWaitAsync(_login, 200);
            (await _app.RefusedAsync("Repository.pull", theirs)).ShouldBe("Commit or discard the 1 change first: switching or pulling brings every flow to another version.");

            await _app.StartWaitingAsync();
            (await _app.RefusedAsync("Repository.pull", theirs)).ShouldBe("A flow is executing. Stop it, or let it finish, then try again.");
        }

        [Fact]
        public async Task Until_the_app_has_made_the_repository_it_is_refused()
        {
            (await _app.RefusedAsync("Repository.pull", "main")).ShouldContain("valid Git repository");
        }
    }
}
