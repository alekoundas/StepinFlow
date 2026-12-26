using System.Numerics.Tensors;
using Business.Ai.AiDocuments;
using Core.Paths;
using Tests.Shared;

namespace Business.Tests.Ai.AiDocuments
{
    /// <summary>A text as a vector, so that texts about the same thing point the same way.</summary>
    public sealed class OnnxEmbeddingServiceTests : IDisposable
    {
        private readonly PathService _paths;
        private readonly OnnxEmbeddingService _embedder;

        public OnnxEmbeddingServiceTests()
        {
            string folder = Directory.CreateTempSubdirectory("stepinflow-embedder-").FullName;
            _paths = new PathService(folder, aiModelsPath: Path.Combine(folder, "AiModels"));
            _embedder = new OnnxEmbeddingService(_paths);
        }

        public void Dispose()
        {
            _embedder.Dispose();
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        private static float Nearness(float[] one, float[] other)
        {
            return TensorPrimitives.CosineSimilarity(one, other);
        }

        // ================================================================
        // Vectors
        // ================================================================

        [Fact]
        public void Texts_about_the_same_thing_are_near_each_other()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "template", "loop");

            float[] templates = _embedder.EmbedChunk("Cut the Templates again.");
            float[] template = _embedder.EmbedChunk("Which template was found?");
            float[] loop = _embedder.EmbedChunk("A loop repeats its steps.");

            _embedder.Dimensions.ShouldBe(384);
            templates.Length.ShouldBe(384);
            Nearness(templates, template).ShouldBe(1f, 0.001f);
            Nearness(templates, loop).ShouldBe(0f, 0.001f);
        }

        // The search counts on it, as it compares directions alone.
        [Fact]
        public void Every_vector_is_as_long()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "template", "loop");

            TensorPrimitives.Norm(_embedder.EmbedChunk("template")).ShouldBe(1f, 0.001f);
            TensorPrimitives.Norm(_embedder.EmbedChunk("template and loop")).ShouldBe(1f, 0.001f);
            TensorPrimitives.Norm(_embedder.EmbedChunk("Neither.")).ShouldBe(1f, 0.001f);
        }

        // As the real model was trained: "Represent this sentence for searching relevant passages: ".
        [Fact]
        public void A_question_is_read_as_one_and_a_text_as_it_stands()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "template", "passages");

            Nearness(_embedder.EmbedQuery("template"), _embedder.EmbedChunk("template passages")).ShouldBe(1f, 0.001f);
            Nearness(_embedder.EmbedChunk("template"), _embedder.EmbedChunk("template passages")).ShouldBeLessThan(0.8f);
        }

        // 512 with the mark at each end, which is all the real model takes.
        [Theory]
        [InlineData(509, true)]
        [InlineData(510, false)]
        public void A_text_longer_than_the_model_takes_is_cut(int wordsBefore, bool isRead)
        {
            TestModelFiles.WriteTextEmbedder(_paths, "template", "word");
            string text = string.Concat(Enumerable.Repeat("word ", wordsBefore)) + "template";

            Nearness(_embedder.EmbedChunk(text), _embedder.EmbedChunk("template")).ShouldBe(isRead ? 0.707f : 0f, 0.01f);
        }

        // ================================================================
        // The model's files
        // ================================================================

        [Fact]
        public void Without_its_files_there_is_no_embedder()
        {
            _embedder.IsAvailable().ShouldBeFalse();
            _embedder.ModelFingerprint().ShouldBeEmpty();
            Should.Throw<InvalidOperationException>(() => _embedder.EmbedChunk("template")).Message.ShouldBe($"The embedding model is not available at {Path.Combine(_paths.GetAiModelsPath(), "text-embedder.onnx")}.");
        }

        [Theory]
        [InlineData("text-embedder.onnx")]
        [InlineData("text-embedder-vocab.txt")]
        public void With_one_of_its_two_files_missing_there_is_none_either(string missing)
        {
            TestModelFiles.WriteTextEmbedder(_paths, "template");
            File.Delete(Path.Combine(_paths.GetAiModelsPath(), missing));

            _embedder.IsAvailable().ShouldBeFalse();
        }

        [Fact]
        public void A_download_that_stopped_half_way_is_no_embedder()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "template");
            string model = Path.Combine(_paths.GetAiModelsPath(), "text-embedder.onnx");
            File.WriteAllBytes(model, File.ReadAllBytes(model)[..2000]);

            _embedder.IsAvailable().ShouldBeFalse();
        }

        // Looked for once: a missing model is not looked for again with every question.
        [Fact]
        public void Files_that_come_later_count_from_the_next_launch()
        {
            _embedder.IsAvailable().ShouldBeFalse();
            TestModelFiles.WriteTextEmbedder(_paths, "template");

            _embedder.IsAvailable().ShouldBeFalse();
            using OnnxEmbeddingService next = new OnnxEmbeddingService(_paths);
            next.IsAvailable().ShouldBeTrue();
        }

        [Fact]
        public void Another_model_has_another_fingerprint()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "template");
            string one = _embedder.ModelFingerprint();
            TestModelFiles.WriteTextEmbedder(_paths, "template", "loop");
            string other = _embedder.ModelFingerprint();

            one.ShouldStartWith("384-");
            other.ShouldNotBe(one);
        }

        // The hosted service that makes the index and the first question can ask at the same moment.
        [Fact]
        public async Task Two_that_ask_first_at_once_both_get_it()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "template");
            using Barrier start = new Barrier(2);

            bool[] answers = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
            {
                start.SignalAndWait();
                return _embedder.IsAvailable();
            })));

            answers.ShouldAllBe(x => x);
        }

        // ================================================================
        // The real model
        // ================================================================

        [Fact]
        public void The_real_model_finds_the_text_that_answers_a_question()
        {
            PathService paths = new PathService(_paths.GetAppDataPath());
            Assert.SkipUnless(File.Exists(Path.Combine(paths.GetAiModelsPath(), "text-embedder.onnx")), "The text embedder is not in AiModels. Run npm run models.");
            using OnnxEmbeddingService real = new OnnxEmbeddingService(paths);

            float[] question = real.EmbedQuery("How do I click on something that moves around the screen?");
            float[] answer = real.EmbedChunk("Search Image looks for a template image and hands its place to the click under Success.");
            float[] other = real.EmbedChunk("Notify sends a message to a Discord channel through a bot's webhook.");

            Nearness(question, answer).ShouldBeGreaterThan(Nearness(question, other) + 0.05f);
        }
    }
}
