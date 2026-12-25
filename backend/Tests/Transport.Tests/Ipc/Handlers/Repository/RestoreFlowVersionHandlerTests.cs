using Core.Models.Dtos.FlowScript;
using Core.Models.Dtos.Repository;
using static Tests.Shared.TestToken;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Restore: an older version of a flow comes back, as a change to commit.</summary>
    public sealed class RestoreFlowVersionHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;

        public RestoreFlowVersionHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private static RepositoryFlowCommitRequestDto Version(int flowId, string sha)
        {
            return new RepositoryFlowCommitRequestDto { FlowId = flowId, Sha = sha };
        }

        [Fact]
        public async Task The_older_version_is_back_and_the_newer_one_stays_in_the_history()
        {
            await _repository.StartAsync();
            int login = _repository.AddFlow("Login", 100);
            await _repository.WriteAsync(login);
            string first = await _repository.CommitAsync("A login");
            await _repository.SetWaitAsync(login, 200);
            await _repository.CommitAsync("Slower");

            FlowScriptImportResultDto result = await _app.CallAsync<FlowScriptImportResultDto>("Repository.restore", Version(login, first));

            (result.IsSuccess, result.FlowId).ShouldBe((true, login));
            (await _repository.WaitOfAsync(login)).ShouldBe(100);
            (await _app.CallAsync<RepositoryStatusDto>("Repository.getStatus")).Flows.Select(x => x.FlowName).ShouldBe(["Login"]);
            (await _app.CallAsync<List<RepositoryCommitDto>>("Repository.getFlowHistory", login)).Count.ShouldBe(2);
        }

        [Fact]
        public async Task A_commit_without_the_flow_is_refused()
        {
            await _repository.StartAsync();
            await _repository.WriteAsync(_repository.AddFlow("Buy", 100));
            string before = await _repository.CommitAsync("Without it");
            int login = _repository.AddFlow("Login", 100);

            (await _app.RefusedAsync("Repository.restore", Version(login, before))).ShouldBe("That commit does not have this flow.");
            (await _app.RefusedAsync("Repository.restore", Version(login, new string('a', 40)))).ShouldBe("That commit does not have this flow.");
        }

        // Written by hand, or by a version of the app whose script was another.
        [Fact]
        public async Task A_version_that_does_not_read_leaves_the_flow_as_it_is()
        {
            int login = _repository.AddFlow("Login", 100);
            await _repository.StartAsync();
            await File.AppendAllTextAsync(Path.Combine(_repository.Folder, "Login.sflw"), "\nSing a song\n", Ct);
            string broken = await _repository.CommitAsync("Broken");

            (await _app.RefusedAsync("Repository.restore", Version(login, broken))).ShouldContain("Sing");

            (await _repository.WaitOfAsync(login)).ShouldBe(100);
        }

        [Fact]
        public async Task Until_the_app_has_made_the_repository_it_is_refused()
        {
            int login = _repository.AddFlow("Login", 100);

            (await _app.RefusedAsync("Repository.restore", Version(login, "main"))).ShouldContain("valid Git repository");
        }
    }
}
