using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A new branch from the last commit.</summary>
    public sealed class CreateRepositoryBranchHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;

        public CreateRepositoryBranchHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_is_switched_to_and_what_is_not_committed_comes_along()
        {
            int login = _repository.AddFlow("Login", 100);
            await _repository.StartAsync();
            await _repository.SetWaitAsync(login, 200);

            RepositoryBranchDto branch = await _app.CallAsync<RepositoryBranchDto>("Repository.createBranch", " slower ");

            (branch.Name, branch.IsCurrent).ShouldBe(("slower", true));
            RepositoryStatusDto status = await _app.CallAsync<RepositoryStatusDto>("Repository.getStatus");
            (status.Branch, status.ChangeCount).ShouldBe(("slower", 1));
            (await _repository.WaitOfAsync(login)).ShouldBe(200);
        }

        // Git keeps a branch as a file, and Windows ignores case.
        [Theory]
        [InlineData(" ", "A branch needs a name.")]
        [InlineData("two words", "Git does not take that as a branch name: no spaces, none of ~ ^ : ? * [ \\, and no two dots in a row.")]
        [InlineData("MAIN", "There is already a branch called \"main\".")]
        public async Task A_name_git_does_not_take_or_one_taken_is_refused(string name, string refusal)
        {
            await _repository.StartAsync();

            (await _app.RefusedAsync("Repository.createBranch", name)).ShouldBe(refusal);
        }

        [Fact]
        public async Task Until_the_app_has_made_the_repository_it_is_refused()
        {
            (await _app.RefusedAsync("Repository.createBranch", "slower")).ShouldContain("valid Git repository");
        }
    }
}
