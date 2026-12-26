using Business.Ai.AiDocuments;
using Core.Models.Business;

namespace Business.Tests.Ai.AiDocuments
{
    /// <summary>The user guide that ships inside the app.</summary>
    public sealed class AiDocumentsReaderTests
    {
        [Fact]
        public void Every_page_is_read_in_pieces_the_embedder_can_take()
        {
            IReadOnlyList<AiDocumentChunk> chunks = AiDocumentsReader.Read();

            chunks.Select(x => x.Source).Distinct().Count().ShouldBe(24);
            chunks.ShouldAllBe(x => x.Text.Length <= 2000 && x.Text.StartsWith(x.Citation, StringComparison.Ordinal));

            // Every page has a title of its own, or its pieces would be cited by a file name.
            chunks.ShouldAllBe(x => x.Title != x.Source);
        }

        // The index keeps a piece by its place.
        [Fact]
        public void The_pieces_come_in_the_same_order_every_time()
        {
            AiDocumentsReader.Read().ShouldBe(AiDocumentsReader.Read());
        }

        [Fact]
        public void The_pages_of_a_folder_are_named()
        {
            AiDocumentsReader.DocumentNamesIn("Examples").ShouldBe(["example-crude-oil-price.md", "example-firestone.md"]);
            AiDocumentsReader.DocumentNamesIn("Nowhere").ShouldBeEmpty();
        }

        [Fact]
        public void A_page_is_read_whole_by_its_name()
        {
            AiDocumentsReader.ReadDocument("example-firestone.md").ShouldStartWith("# Example: an idle game, Firestone");
            AiDocumentsReader.ReadDocument("Troubleshooting.MD").ShouldStartWith("# ");

            Should.Throw<InvalidOperationException>(() => AiDocumentsReader.ReadDocument("nowhere.md")).Message.ShouldBe("nowhere.md is not among the AI documents.");
        }
    }
}
