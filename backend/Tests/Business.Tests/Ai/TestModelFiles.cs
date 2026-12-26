using Core.Paths;

namespace Business.Tests.Ai
{
    /// <summary>
    /// The models a download puts beside the app, made small enough for a test to know what they
    /// answer. The app loads and asks them as it does the real ones.
    /// </summary>
    internal static class TestModelFiles
    {
        /// <summary>
        /// An embedder that knows a few words: texts are as near as the words they share. A word
        /// is known in its plural too, and any other counts for nothing.
        /// </summary>
        public static void WriteTextEmbedder(IPathService paths, params string[] words)
        {
            const int DIMENSIONS = 384;
            string[] marks = ["[PAD]", "[UNK]", "[CLS]", "[SEP]", "[MASK]", "##s"];
            int start = Array.IndexOf(marks, "[CLS]");

            // A row for each word, pointing its own way. The mark every text starts with has a
            // little of its own, so a text without a known word still points somewhere.
            float[] rows = new float[(marks.Length + words.Length) * DIMENSIONS];
            rows[start * DIMENSIONS + DIMENSIONS - 1] = 0.01f;
            for (int i = 0; i < words.Length; i++)
                rows[(marks.Length + i) * DIMENSIONS + i] = 1f;

            OnnxModelWriter model = new OnnxModelWriter();
            model.TakesWhole("input_ids");
            model.TakesWhole("attention_mask");
            model.TakesWhole("token_type_ids");
            model.Holds("rows", [marks.Length + words.Length, DIMENSIONS], rows);
            model.Does("Gather", ["rows", "input_ids"], "words", ("axis", [0]));
            model.Does("ReduceMax", ["words"], "text", ("axes", [1]), ("keepdims", [1]));

            // As in the real one, a vector for each word follows the one that stands for the text.
            model.Does("Concat", ["text", "words"], "last_hidden_state", ("axis", [1]));
            model.Gives("last_hidden_state");

            model.Save(PathOf(paths, "text-embedder.onnx"));
            File.WriteAllText(PathOf(paths, "text-embedder-vocab.txt"), string.Join("\n", [.. marks, .. words]));
        }

        /// <summary>
        /// A detector that sees an element around every pixel of a colour, the brighter the surer.
        /// Red ones are looked for in cells of 8 pixels, green ones in 16 and blue ones in 32, and
        /// an element reaches that many cells from the middle of its own to each side.
        /// </summary>
        public static void WriteElementDetector(IPathService paths, float reach)
        {
            OnnxModelWriter model = new OnnxModelWriter();
            model.Takes("images");
            model.Holds("slope", [1], [40f]);
            model.Holds("middle", [1], [20f]);

            string[] colours = ["red", "green", "blue"];
            for (int i = 0; i < colours.Length; i++)
            {
                string colour = colours[i];
                int cell = 8 << i;
                int cells = 640 / cell;

                model.HoldsWhole($"{colour}_plane", i);
                model.Does("Gather", ["images", $"{colour}_plane"], colour, ("axis", [1]));
                model.Does("MaxPool", [colour], $"{colour}_brightest", ("kernel_shape", [cell, cell]), ("strides", [cell, cell]));
                model.Does("Mul", [$"{colour}_brightest", "slope"], $"{colour}_steep");
                model.Does("Sub", [$"{colour}_steep", "middle"], $"{colour}_scores");
                model.Gives($"{colour}_scores");

                model.Holds($"{colour}_reach", [1, 4, cells, cells], Enumerable.Repeat(reach, 4 * cells * cells).ToArray());
                model.Does("Identity", [$"{colour}_reach"], $"{colour}_distances");
                model.Gives($"{colour}_distances");
            }

            model.Save(PathOf(paths, "element-detector.onnx"));
        }

        private static string PathOf(IPathService paths, string fileName)
        {
            Directory.CreateDirectory(paths.GetAiModelsPath());
            return Path.Combine(paths.GetAiModelsPath(), fileName);
        }
    }
}
