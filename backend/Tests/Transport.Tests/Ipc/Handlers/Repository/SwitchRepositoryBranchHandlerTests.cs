using Core.Enums;
using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Another branch: every flow becomes what it is there.</summary>
    public sealed class SwitchRepositoryBranchHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;

        public SwitchRepositoryBranchHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<RepositoryBranchSwitchDto> SwitchAsync(string branch)
        {
            return _app.CallAsync<RepositoryBranchSwitchDto>("Repository.switchBranch", branch);
        }

        [Fact]
        public async Task The_flows_are_the_branchs_and_the_ones_it_does_not_have_wait_hidden()
        {
            int login = _repository.AddFlow("Login", 100);
            await _repository.StartAsync();
            await _app.CallAsync<RepositoryBranchDto>("Repository.createBranch", "slower");
            int buy = _repository.AddFlow("Buy", 300);
            await _repository.WriteAsync(buy);
            await _repository.SetWaitAsync(login, 200);
            await _repository.CommitAsync("Slower, and buys");

            RepositoryBranchSwitchDto toMain = await SwitchAsync("main");
            int loginOnMain = await _repository.WaitOfAsync(login);
            List<string> flowsOnMain = await _repository.FlowsAsync();
            RepositoryBranchSwitchDto back = await SwitchAsync("slower");

            toMain.Flows.Select(x => (x.FlowId, x.Name, x.Change, x.IsDone)).ShouldBe([(buy, "Buy", GitChangeKindEnum.DELETED, true), (login, "Login", GitChangeKindEnum.MODIFIED, true)]);
            loginOnMain.ShouldBe(100);
            flowsOnMain.ShouldBe(["Login"]);
            back.Flows.Select(x => (x.FlowId, x.Change)).ShouldBe([(buy, GitChangeKindEnum.ADDED), (login, GitChangeKindEnum.MODIFIED)], ignoreOrder: true);
            (await _repository.WaitOfAsync(login)).ShouldBe(200);
            (await _repository.FlowsAsync()).ShouldBe(["Buy", "Login"], ignoreOrder: true);
        }

        [Fact]
        public async Task What_is_not_committed_would_be_lost_so_it_is_refused()
        {
            int login = _repository.AddFlow("Login", 100);
            await _repository.StartAsync();
            await _app.CallAsync<RepositoryBranchDto>("Repository.createBranch", "slower");
            await _repository.SetWaitAsync(login, 200);

            (await _app.RefusedAsync("Repository.switchBranch", "main")).ShouldBe("Commit or discard the 1 change first: switching or pulling brings every flow to another version.");

            (await _repository.WaitOfAsync(login)).ShouldBe(200);
        }

        // It reads its steps from the rows a switch replaces.
        [Fact]
        public async Task While_a_flow_is_executing_it_is_refused()
        {
            await _repository.StartAsync();
            await _app.StartWaitingAsync();

            (await _app.RefusedAsync("Repository.switchBranch", "main")).ShouldBe("A flow is executing. Stop it, or let it finish, then try again.");
        }

        [Fact]
        public async Task A_branch_that_is_not_there_and_a_repository_not_made_yet_are_refused()
        {
            (await _app.RefusedAsync("Repository.switchBranch", "main")).ShouldContain("valid Git repository");
            await _repository.StartAsync();

            (await _app.RefusedAsync("Repository.switchBranch", "nowhere")).ShouldBe("There is no branch called \"nowhere\".");
        }
    }
}
