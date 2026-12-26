using System.Text;

namespace Business.Tests.Ai
{
    /// <summary>
    /// Writes a model of a few steps in the real ones' file format. That is ONNX, a protobuf
    /// message, whose fields go by the numbers in onnx.proto.
    /// </summary>
    internal sealed class OnnxModelWriter
    {
        private const int VARINT = 0;
        private const int LENGTH_DELIMITED = 2;

        private const long FORMAT_VERSION = 8;
        private const long OPERATIONS_VERSION = 13;
        private const long FLOAT = 1;
        private const long INT64 = 7;

        private readonly List<byte> _graph = [.. Field(2, "graph")];


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>An input of whole numbers.</summary>
        public void TakesWhole(string name)
        {
            _graph.AddRange(Field(11, Value(name, INT64)));
        }

        /// <summary>An input of fractions.</summary>
        public void Takes(string name)
        {
            _graph.AddRange(Field(11, Value(name, FLOAT)));
        }

        /// <summary>What a step gave, as an output of the model.</summary>
        public void Gives(string name)
        {
            _graph.AddRange(Field(12, Value(name, FLOAT)));
        }

        /// <summary>Numbers of the model's own.</summary>
        public void Holds(string name, long[] size, float[] values)
        {
            _graph.AddRange(Field(5, Numbers(name, size, FLOAT, values)));
        }

        /// <summary>Whole numbers of the model's own.</summary>
        public void HoldsWhole(string name, params long[] values)
        {
            _graph.AddRange(Field(5, Numbers(name, [values.Length], INT64, values)));
        }

        /// <summary>One step: an operation by ONNX's name for it, on inputs or on what came before.</summary>
        public void Does(string operation, string[] on, string gives, params (string Name, long[] Values)[] settings)
        {
            List<byte> node = [.. on.SelectMany(x => Field(1, x)), .. Field(2, gives), .. Field(4, operation)];
            foreach ((string name, long[] values) in settings)
                node.AddRange(Field(5, Setting(name, values)));

            _graph.AddRange(Field(1, node));
        }

        public void Save(string path)
        {
            byte[] operations = Field(2, OPERATIONS_VERSION);
            File.WriteAllBytes(path, [.. Field(1, FORMAT_VERSION), .. Field(8, operations), .. Field(7, _graph)]);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static byte[] Value(string name, long type)
        {
            byte[] tensor = Field(1, type);
            return [.. Field(1, name), .. Field(2, Field(1, tensor))];
        }

        private static byte[] Numbers(string name, long[] size, long type, Array values)
        {
            byte[] raw = new byte[Buffer.ByteLength(values)];
            Buffer.BlockCopy(values, 0, raw, 0, raw.Length);

            return [.. size.SelectMany(x => Field(1, x)), .. Field(2, type), .. Field(8, name), .. Field(9, raw)];
        }

        // ONNX has one kind of setting for a number and one for a list. The lists used here all say so in their name.
        private static byte[] Setting(string name, long[] values)
        {
            const long ONE = 2;
            const long LIST = 7;

            if (name is "axis" or "keepdims")
                return [.. Field(1, name), .. Field(3, values[0]), .. Field(20, ONE)];

            return [.. Field(1, name), .. values.SelectMany(x => Field(8, x)), .. Field(20, LIST)];
        }

        private static byte[] Field(int number, string value)
        {
            return Field(number, Encoding.UTF8.GetBytes(value));
        }

        private static byte[] Field(int number, IReadOnlyCollection<byte> value)
        {
            return [.. Varint((number << 3) | LENGTH_DELIMITED), .. Varint(value.Count), .. value];
        }

        private static byte[] Field(int number, long value)
        {
            return [.. Varint((number << 3) | VARINT), .. Varint(value)];
        }

        // Seven bits to a byte, the lowest first, each but the last marked as having more after it.
        private static List<byte> Varint(long value)
        {
            List<byte> bytes = new List<byte>();
            for (; value > 127; value >>= 7)
                bytes.Add((byte)(value & 127 | 128));

            bytes.Add((byte)value);
            return bytes;
        }
    }
}
