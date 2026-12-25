using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.Repository;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>One flow against the last commit, in the editor's Changes view.</summary>
    public sealed class GetFlowRepositoryChangesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;

        public GetFlowRepositoryChangesHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<RepositoryFlowChangesDto> ChangesAsync(int flowId)
        {
            return _app.CallAsync<RepositoryFlowChangesDto>("Repository.getFlowChanges", flowId);
        }

        [Fact]
        public async Task The_script_comes_as_it_is_and_as_it_was_committed()
        {
            int flowId = _repository.AddFlow("Login", 100);
            int another = _repository.AddFlow("Another", 100);
            await _repository.StartAsync();
            await _repository.SetWaitAsync(flowId, 200);
            await _repository.SetWaitAsync(another, 200);

            RepositoryFlowChangesDto changes = await ChangesAsync(flowId);

            (changes.FlowId, changes.ScriptPath, changes.ChangeCount).ShouldBe((flowId, "Login.sflw", 1));
            changes.Script.ShouldContain("200ms");
            changes.CommittedScript.ShouldNotBeNull().ShouldContain("100ms");
            changes.Images.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_flow_never_committed_has_no_script_before()
        {
            await _repository.StartAsync();
            int flowId = _repository.AddFlow("Login", 100);
            await _repository.WriteAsync(flowId);

            RepositoryFlowChangesDto changes = await ChangesAsync(flowId);

            changes.Script.ShouldContain("100ms");
            changes.CommittedScript.ShouldBeNull();
        }

        [Fact]
        public async Task A_picture_changed_added_or_taken_out_comes_with_what_there_was_and_is()
        {
            byte[] first = _app.Png(TestPicture.Noise(20, 20, seed: 1));
            byte[] second = _app.Png(TestPicture.Noise(20, 20, seed: 2));
            byte[] edited = _app.Png(TestPicture.Noise(20, 20, seed: 3));
            byte[] captured = _app.Png(TestPicture.Noise(20, 20, seed: 4));
            FlowStep search = _repository.AddSearch("Chests", first, second);
            await _repository.StartAsync();
            FlowStepDto form = await _app.CallAsync<FlowStepDto>("FlowStep.get", search.Id);
            List<FlowStepTemplateDto> templates = form.FlowStepTemplates.ToList();
            templates[0].FlowTemplate.ShouldNotBeNull().TemplateImage = edited;
            form.FlowStepTemplates = [templates[0], new FlowStepTemplateDto { FlowTemplate = new FlowTemplateDto { TemplateImage = captured } }];
            await _app.CallAsync<FlowStepDto>("FlowStep.update", form);
            await _repository.WriteAsync(search.RootId);

            RepositoryFlowChangesDto changes = await ChangesAsync(search.RootId);

            changes.ChangeCount.ShouldBe(4, "the script and three pictures");
            ShouldShow(changes, GitChangeKindEnum.MODIFIED, first, edited).ShouldBe("template-aaaaa.png");
            ShouldShow(changes, GitChangeKindEnum.DELETED, second, null).ShouldBe("template-bbbbb.png");
            ShouldShow(changes, GitChangeKindEnum.ADDED, null, captured).ShouldEndWith(".png");
        }

        [Fact]
        public async Task A_flow_that_is_gone_or_a_repository_not_made_yet_is_refused()
        {
            int flowId = _repository.AddFlow("Login", 100);

            (await _app.RefusedAsync("Repository.getFlowChanges", 99)).ShouldBe("That flow no longer exists.");
            (await _app.RefusedAsync("Repository.getFlowChanges", flowId)).ShouldContain("valid Git repository");
        }

        // Gives its name.
        private static string ShouldShow(RepositoryFlowChangesDto changes, GitChangeKindEnum kind, byte[]? before, byte[]? after)
        {
            RepositoryImageChangeDto image = changes.Images.Where(x => x.Kind == kind).ShouldHaveSingleItem();
            image.Before.ShouldBe(before);
            image.After.ShouldBe(after);

            return image.Name;
        }
    }
}
