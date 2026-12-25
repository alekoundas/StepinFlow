using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The commit dialog's button.</summary>
    public sealed class CommitRepositoryHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;

        public CommitRepositoryHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Only_the_files_picked_go_in()
        {
            await _repository.StartAsync();
            await _repository.WriteAsync(_repository.AddFlow("Login", 100));
            await _repository.WriteAsync(_repository.AddFlow("Buy", 100));

            RepositoryCommitDto commit = await _app.CallAsync<RepositoryCommitDto>("Repository.commit", new RepositoryCommitRequestDto { Message = " A login ", Paths = ["Login.sflw"] });

            (commit.Message, commit.AuthorName, commit.ShortSha).ShouldBe(("A login", "Somebody", commit.Sha[..7]));
            (await _app.CallAsync<List<RepositoryFileChangeDto>>("Repository.getChanges")).Select(x => x.Path).ShouldBe(["Buy.sflw"]);
            _app.Broadcasts.Sent.ShouldContain(x => x.Payload is RepositoryChangedDto, "the pages read it again");
        }

        [Theory]
        [InlineData(" ", "Login.sflw", "A commit needs a message: say what changed.")]
        [InlineData("A login", null, "Pick at least one file to commit.")]
        [InlineData("A login", "../outside.sflw", "Only files inside the repository can be committed.")]
        public async Task A_commit_that_says_or_picks_nothing_is_refused(string message, string? path, string refusal)
        {
            await _repository.StartAsync();
            List<string> paths = path == null ? [] : [path];

            (await _app.RefusedAsync("Repository.commit", new RepositoryCommitRequestDto { Message = message, Paths = paths })).ShouldBe(refusal);
        }

        // Committed meanwhile, from another window or by hand.
        [Fact]
        public async Task What_git_refuses_is_told_in_gits_words()
        {
            _repository.AddFlow("Login", 100);
            await _repository.StartAsync();

            (await _app.RefusedAsync("Repository.commit", new RepositoryCommitRequestDto { Message = "Again", Paths = ["Login.sflw"] })).ShouldContain("nothing to commit");
        }
    }
}
