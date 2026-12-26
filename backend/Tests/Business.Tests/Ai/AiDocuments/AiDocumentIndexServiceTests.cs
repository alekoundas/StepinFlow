using System.Security.Cryptography;
using System.Text;
using Business.Ai.AiDocuments;
using Cloud.Unum.USearch;
using Core.Models.Business;
using Core.Paths;
using Tests.Shared;

namespace Business.Tests.Ai.AiDocuments
{
    /// <summary>The user guide searched by meaning, its index made once and kept on the disk between launches.</summary>
    public sealed class AiDocumentIndexServiceTests : IDisposable
    {
        private readonly PathService _paths;

        public AiDocumentIndexServiceTests()
        {
            string folder = Directory.CreateTempSubdirectory("stepinflow-index-").FullName;
            _paths = new PathService(folder, aiModelsPath: Path.Combine(folder, "AiModels"));
            TestModelFiles.WriteTextEmbedder(_paths, "template", "loop", "browser", "zebra");
        }

        public void Dispose()
        {
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        private string[] IndexFiles()
        {
            return Directory.GetFiles(_paths.GetAiDocumentsIndexDataPath());
        }

        // One launch of the app: whatever it does with the index, on an embedder of its own.
        private void Launch(Action<AiDocumentIndexService> use)
        {
            using OnnxEmbeddingService embedder = new OnnxEmbeddingService(_paths);
            using AiDocumentIndexService index = new AiDocumentIndexService(embedder, _paths);

            use(index);
        }

        private void ShouldFindLoops()
        {
            Launch(x => x.Search("loop", 3).ShouldNotBeEmpty());
        }

        // ================================================================
        // Searching
        // ================================================================

        [Fact]
        public void The_nearest_pieces_are_found_the_nearest_first()
        {
            Launch(index =>
            {
                IReadOnlyList<AiDocumentSearchResult> results = index.Search("Can a loop use a template?", 5);

                results.Count.ShouldBe(5);
                results.Select(x => x.Score).ShouldBe(results.Select(x => x.Score).OrderDescending());
                results[0].Score.ShouldBe(1f, 0.001f);
                results[0].Chunk.Text.ShouldContain("loop", Case.Insensitive);
                results[0].Chunk.Text.ShouldContain("template", Case.Insensitive);
            });
        }

        // Saying nothing is better than handing over the least bad piece.
        [Fact]
        public void A_question_the_guide_does_not_answer_finds_nothing()
        {
            Launch(index =>
            {
                index.Search("Where do zebras live?", 5).ShouldBeEmpty();
                index.Search(" ", 5).ShouldBeEmpty();
            });
        }

        [Fact]
        public void Without_an_embedder_there_is_nothing_to_search()
        {
            Directory.Delete(_paths.GetAiModelsPath(), recursive: true);

            Launch(index =>
            {
                index.IsAvailable().ShouldBeFalse();
                index.Search("loop", 5).ShouldBeEmpty();
            });
            IndexFiles().ShouldBeEmpty();
        }

        // The hosted service that makes it and the first question can ask at the same moment.
        [Fact]
        public async Task Two_that_ask_first_at_once_both_get_it()
        {
            using OnnxEmbeddingService embedder = new OnnxEmbeddingService(_paths);
            using AiDocumentIndexService index = new AiDocumentIndexService(embedder, _paths);
            using Barrier start = new Barrier(2);

            bool[] answers = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
            {
                start.SignalAndWait();
                return index.IsAvailable();
            })));

            answers.ShouldAllBe(x => x);
        }

        // ================================================================
        // Its file
        // ================================================================

        [Fact]
        public void The_first_launch_makes_the_index_and_the_next_one_keeps_it()
        {
            Launch(x => x.IsAvailable().ShouldBeTrue());

            string file = IndexFiles().ShouldHaveSingleItem();
            DateTime made = File.GetLastWriteTimeUtc(file).AddDays(-1);
            File.SetLastWriteTimeUtc(file, made);

            ShouldFindLoops();
            IndexFiles().ShouldBe([file]);
            File.GetLastWriteTimeUtc(file).ShouldBe(made);
        }

        [Fact]
        public void Another_embedder_gets_an_index_of_its_own_and_the_old_one_goes()
        {
            Launch(x => x.IsAvailable().ShouldBeTrue());
            string old = IndexFiles().ShouldHaveSingleItem();

            TestModelFiles.WriteTextEmbedder(_paths, "loop", "browser");
            ShouldFindLoops();

            IndexFiles().ShouldHaveSingleItem().ShouldNotBe(old);
        }

        // An update of the app brings another guide, and the old index would answer from the last one.
        [Fact]
        public void Its_name_changes_with_the_embedder_and_with_anything_the_guide_says()
        {
            Launch(x => x.IsAvailable().ShouldBeTrue());

            using OnnxEmbeddingService embedder = new OnnxEmbeddingService(_paths);
            string all = embedder.ModelFingerprint() + string.Concat(AiDocumentsReader.Read().Select(x => x.Text));
            string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(all)))[..16];

            Path.GetFileName(IndexFiles().ShouldHaveSingleItem()).ShouldBe($"aidocuments-{hash}.usearch");
        }

        [Fact]
        public void It_is_read_once_a_launch()
        {
            Launch(index =>
            {
                index.IsAvailable().ShouldBeTrue();
                File.Delete(IndexFiles().ShouldHaveSingleItem());

                index.Search("loop", 3).ShouldNotBeEmpty();
                IndexFiles().ShouldBeEmpty();
            });
        }

        [Fact]
        public void Closing_the_app_stops_it_from_being_made_and_the_next_launch_makes_it()
        {
            Launch(x => Should.Throw<OperationCanceledException>(() => x.IsAvailable(new CancellationToken(canceled: true))));
            IndexFiles().ShouldBeEmpty();

            ShouldFindLoops();
            IndexFiles().ShouldHaveSingleItem();
        }

        // The app was killed while it was being written.
        [Fact]
        public void A_file_written_half_is_made_again()
        {
            Launch(x => x.IsAvailable().ShouldBeTrue());
            string file = IndexFiles().ShouldHaveSingleItem();
            long whole = new FileInfo(file).Length;

            File.WriteAllBytes(file, File.ReadAllBytes(file)[..100]);

            ShouldFindLoops();
            new FileInfo(file).Length.ShouldBe(whole);
        }

        [Fact]
        public void A_file_with_too_few_pieces_in_it_is_made_again()
        {
            Launch(x => x.IsAvailable().ShouldBeTrue());
            string file = IndexFiles().ShouldHaveSingleItem();
            long whole = new FileInfo(file).Length;

            using (USearchIndex empty = new USearchIndex(MetricKind.Cos, ScalarKind.Float32, 384))
                empty.Save(file);

            ShouldFindLoops();
            new FileInfo(file).Length.ShouldBe(whole);
        }

        // Windows deletes no file that is open.
        [Fact]
        public void An_old_index_that_cannot_be_deleted_does_not_stop_it()
        {
            string old = Path.Combine(_paths.GetAiDocumentsIndexDataPath(), "aidocuments-old.usearch");
            using FileStream open = new FileStream(old, FileMode.Create, FileAccess.Write, FileShare.None);

            ShouldFindLoops();
        }
    }
}
