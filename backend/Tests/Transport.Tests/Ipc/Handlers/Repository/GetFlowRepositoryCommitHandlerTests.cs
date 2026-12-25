using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.Repository;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What one version changed in a flow.</summary>
    public sealed class GetFlowRepositoryCommitHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;

        public GetFlowRepositoryCommitHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<RepositoryFlowCommitDto> CommitAsync(int flowId, string sha)
        {
            return _app.CallAsync<RepositoryFlowCommitDto>("Repository.getFlowCommit", new RepositoryFlowCommitRequestDto { FlowId = flowId, Sha = sha });
        }

        [Fact]
        public async Task The_script_comes_before_and_after_it()
        {
            await _repository.StartAsync();
            int login = _repository.AddFlow("Login", 100);
            await _repository.WriteAsync(login);
            string added = await _repository.CommitAsync("A login");
            await _repository.SetWaitAsync(login, 200);
            string slower = await _repository.CommitAsync("Slower");

            RepositoryFlowCommitDto first = await CommitAsync(login, added);
            RepositoryFlowCommitDto second = await CommitAsync(login, slower);

            (first.Commit.Message, second.Commit.Message).ShouldBe(("A login", "Slower"));
            first.ScriptBefore.ShouldBeNull();
            first.ScriptAfter.ShouldNotBeNull().ShouldContain("100ms");
            second.ScriptBefore.ShouldBe(first.ScriptAfter);
            second.ScriptAfter.ShouldNotBeNull().ShouldContain("200ms");
        }

        [Fact]
        public async Task A_picture_changed_added_or_taken_out_comes_before_and_after_it()
        {
            byte[] first = _app.Png(TestPicture.Noise(20, 20, seed: 1));
            byte[] edited = _app.Png(TestPicture.Noise(20, 20, seed: 2));
            await _repository.StartAsync();
            FlowStep search = _repository.AddSearch("Chests", first);
            await _repository.WriteAsync(search.RootId);
            string added = await _repository.CommitAsync("Find it");
            FlowStepDto form = await _app.CallAsync<FlowStepDto>("FlowStep.get", search.Id);
            form.FlowStepTemplates.Single().FlowTemplate.ShouldNotBeNull().TemplateImage = edited;
            await _app.CallAsync<FlowStepDto>("FlowStep.update", form);
            await _repository.WriteAsync(search.RootId);
            string changed = await _repository.CommitAsync("Another picture");
            form.FlowStepTemplates = [];
            await _app.CallAsync<FlowStepDto>("FlowStep.update", form);
            await _repository.WriteAsync(search.RootId);
            string removed = await _repository.CommitAsync("No picture");

            ShouldShow(await CommitAsync(search.RootId, added), GitChangeKindEnum.ADDED, null, first);
            ShouldShow(await CommitAsync(search.RootId, changed), GitChangeKindEnum.MODIFIED, first, edited);
            ShouldShow(await CommitAsync(search.RootId, removed), GitChangeKindEnum.DELETED, edited, null);
        }

        [Fact]
        public async Task A_commit_or_a_flow_that_is_not_there_is_refused()
        {
            int login = _repository.AddFlow("Login", 100);
            RepositoryFlowCommitRequestDto noCommit = new RepositoryFlowCommitRequestDto { FlowId = login, Sha = new string('a', 40) };
            (await _app.RefusedAsync("Repository.getFlowCommit", noCommit)).ShouldContain("valid Git repository");
            await _repository.StartAsync();

            (await _app.RefusedAsync("Repository.getFlowCommit", noCommit)).ShouldBe("That commit or that flow is not there any more.");
            (await _app.RefusedAsync("Repository.getFlowCommit", new RepositoryFlowCommitRequestDto { FlowId = 99 })).ShouldBe("That commit or that flow is not there any more.");
        }

        private static void ShouldShow(RepositoryFlowCommitDto commit, GitChangeKindEnum kind, byte[]? before, byte[]? after)
        {
            RepositoryImageChangeDto image = commit.Images.ShouldHaveSingleItem();
            (image.Name, image.Kind).ShouldBe(("template-aaaaa.png", kind));
            image.Before.ShouldBe(before);
            image.After.ShouldBe(after);
        }
    }
}
