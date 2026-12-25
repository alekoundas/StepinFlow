using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The branches to switch to.</summary>
    public sealed class GetRepositoryBranchesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestApp _otherPc = new TestApp();
        private readonly TestRepository _repository;

        public GetRepositoryBranchesHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public async ValueTask DisposeAsync()
        {
            await _otherPc.DisposeAsync();
            await _app.DisposeAsync();
        }

        [Fact]
        public async Task This_PCs_branches_come_by_name_and_then_the_ones_only_the_remote_has()
        {
            TestRepository other = new TestRepository(_otherPc);
            await _repository.StartAsync();
            await _repository.ShareAsync();
            await other.JoinAsync(_repository);
            await _otherPc.CallAsync<RepositoryBranchDto>("Repository.createBranch", "a-theirs");
            await _otherPc.CallAsync<RepositoryPushDto>("Repository.push");
            await _app.CallAsync<RepositoryBranchDto>("Repository.createBranch", "mine");
            await _app.CallAsync<RepositoryPushDto>("Repository.push");

            List<RepositoryBranchDto> branches = await _app.CallAsync<List<RepositoryBranchDto>>("Repository.getBranches");

            branches.Select(x => (x.Name, x.IsCurrent, x.IsRemoteOnly)).ShouldBe([("main", false, false), ("mine", true, false), ("a-theirs", false, true)]);
            branches.ShouldAllBe(x => x.LastCommitAt.Year >= 2026);
        }

        [Fact]
        public async Task Until_the_app_has_made_the_repository_it_is_refused()
        {
            (await _app.RefusedAsync("Repository.getBranches")).ShouldContain("valid Git repository");
        }
    }
}
