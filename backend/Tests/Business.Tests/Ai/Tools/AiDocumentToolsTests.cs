using Business.Ai.AiDocuments;
using Business.Ai.Tools;
using Tests.Shared;

namespace Business.Tests.Ai.Tools
{
    /// <summary>What the model is given of the user guide.</summary>
    public sealed class AiDocumentToolsTests : IAsyncDisposable
    {
        private readonly TestServices _services = new TestServices();

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        [Fact]
        public void The_five_nearest_pieces_come_with_where_they_are_from()
        {
            TestModelFiles.WriteTextEmbedder(_services.Paths, "loop", "zebra");
            AiDocumentTools tools = new AiDocumentTools(_services.Service<IAiDocumentIndexService>());

            IReadOnlyList<AiDocumentTools.AiDocumentResult> results = tools.SearchAiDocuments("What does a loop do?");

            results.Count.ShouldBe(5);
            results.ShouldAllBe(x => x.Text.StartsWith(x.Source, StringComparison.Ordinal) && x.Text.Contains("loop", StringComparison.OrdinalIgnoreCase));
            tools.SearchAiDocuments("Where do zebras live?").ShouldBeEmpty();
        }

        // The model is told that nothing found means to say so.
        [Fact]
        public void Without_an_embedder_nothing_is_found()
        {
            new AiDocumentTools(_services.Service<IAiDocumentIndexService>()).SearchAiDocuments("What does a loop do?").ShouldBeEmpty();
        }
    }
}
