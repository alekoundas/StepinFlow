using Core.Enums;
using Core.Models.Dtos.Repository;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The files the commit dialog offers.</summary>
    public sealed class GetRepositoryChangesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;
        private readonly byte[] _picture;

        public GetRepositoryChangesHandlerTests()
        {
            _repository = new TestRepository(_app);
            _picture = _app.Png(TestPicture.Noise(20, 20));
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<List<RepositoryFileChangeDto>> ChangesAsync()
        {
            return _app.CallAsync<List<RepositoryFileChangeDto>>("Repository.getChanges");
        }

        // A deleted flow's files are left to commit, though the flow is gone.
        [Fact]
        public async Task Every_file_comes_with_its_flow_and_a_picture_as_it_is_or_was()
        {
            int old = _repository.AddSearch("Old", _picture).RootId;
            await _repository.StartAsync();
            (await ChangesAsync()).ShouldBeEmpty();

            int chests = _repository.AddSearch("Chests", _picture).RootId;
            await _app.DoAsync("Flow.delete", old);
            await _repository.WriteAsync(chests);
            List<RepositoryFileChangeDto> changes = await ChangesAsync();

            changes.Select(x => (x.Path, x.Kind, x.FlowId, x.FlowName, x.IsImage)).ShouldBe([
                ("Chests.sflw", GitChangeKindEnum.ADDED, chests, "Chests", false),
                ("Chests/template-aaaaa.png", GitChangeKindEnum.ADDED, chests, "Chests", true),
                ("Old.sflw", GitChangeKindEnum.DELETED, null, "Old", false),
                ("Old/template-aaaaa.png", GitChangeKindEnum.DELETED, null, "Old", true),
            ]);
            changes.Select(x => x.Image).ShouldBe([null, _picture, null, _picture]);
        }

        [Fact]
        public async Task Until_the_app_has_made_the_repository_it_is_refused()
        {
            (await _app.RefusedAsync("Repository.getChanges")).ShouldContain("valid Git repository");
        }
    }
}
