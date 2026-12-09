using Cloud.Unum.USearch;

namespace Business.Tests.Ai
{
    /// <summary>
    /// USearch's native library, loaded and run for real: everywhere else the documentation index
    /// is a stand-in, so a library this machine cannot load or run fails here.
    /// </summary>
    public sealed class USearchTests : IDisposable
    {
        private const int EMBEDDING_DIMENSIONS = 384;
        private const int VECTOR_COUNT = 50;

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "sflw-usearch-" + Guid.NewGuid().ToString("N")[..8]);

        public USearchTests()
        {
            Directory.CreateDirectory(_folder);
        }

        public void Dispose()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }

        // Built as AiDocumentIndexService builds it, with vector k pointing along axis k.
        private static USearchIndex Filled()
        {
            USearchIndex index = new USearchIndex(
                MetricKind.Cos,
                ScalarKind.Float32,
                EMBEDDING_DIMENSIONS,
                connectivity: 0,
                expansionAdd: 0,
                expansionSearch: 0,
                multi: false);

            for (int key = 0; key < VECTOR_COUNT; key++)
                index.Add((ulong)key, Axis(key));

            return index;
        }

        private static float[] Axis(int position)
        {
            float[] vector = new float[EMBEDDING_DIMENSIONS];
            vector[position] = 1f;
            return vector;
        }

        [Fact]
        public void An_index_finds_the_vector_it_was_given()
        {
            using USearchIndex index = Filled();

            index.Search(Axis(7), 1, out ulong[] keys, out float[] distances);

            keys.ShouldBe([7UL]);
            distances[0].ShouldBe(0f, 0.001);
        }

        [Fact]
        public void An_index_saved_and_loaded_back_keeps_its_vectors()
        {
            string path = Path.Combine(_folder, "index.usearch");
            using USearchIndex saved = Filled();
            saved.Save(path);

            using USearchIndex loaded = new USearchIndex(path, view: false);
            loaded.Search(Axis(7), 1, out ulong[] keys, out float[] _);

            loaded.Size().ShouldBe((ulong)VECTOR_COUNT);
            keys.ShouldBe([7UL]);
        }
    }
}
