using Business.Ai.AiDocuments;
using Business.Tests.Fakes;
using Core.Paths;

namespace Business.Tests.Ai
{
    /// <summary>The help, indexed once and kept on the disk between launches.</summary>
    public sealed class AiDocumentIndexServiceTests : IDisposable
    {
        private readonly PathService _paths = new PathService(Directory.CreateTempSubdirectory("stepinflow-index-").FullName);
        private readonly FakeEmbeddingService _embeddings = new FakeEmbeddingService { IsReady = true, Words = { "template", "loop", "browser" } };

        public void Dispose()
        {
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        [Fact]
        public void The_first_launch_makes_the_index_and_the_next_one_keeps_it()
        {
            using (AiDocumentIndexService first = new AiDocumentIndexService(_embeddings, _paths))
                first.IsAvailable().ShouldBeTrue();

            string file = Directory.GetFiles(_paths.GetAiDocumentsIndexDataPath()).ShouldHaveSingleItem();
            DateTime made = File.GetLastWriteTimeUtc(file).AddDays(-1);
            File.SetLastWriteTimeUtc(file, made);

            using (AiDocumentIndexService next = new AiDocumentIndexService(_embeddings, _paths))
                next.Search("loop", 3).ShouldNotBeEmpty();

            Directory.GetFiles(_paths.GetAiDocumentsIndexDataPath()).ShouldBe([file]);
            File.GetLastWriteTimeUtc(file).ShouldBe(made);
        }
    }
}
