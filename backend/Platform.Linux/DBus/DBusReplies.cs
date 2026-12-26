using Platform.Linux.Models;
using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// What a call answered or a signal said, read out of its message and its D-Bus variants.
    /// </summary>
    internal static class DBusReplies
    {
        public static string ReadString(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadString();
        }

        public static bool ReadBool(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadBool();
        }

        public static int ReadInt32(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadInt32();
        }

        public static uint ReadUInt32(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadUInt32();
        }

        /// <summary>A string or object path. empty when it is missing.</summary>
        public static string ReadText(Dictionary<string, VariantValue> results, string key)
        {
            if (!results.TryGetValue(key, out VariantValue value))
                return string.Empty;

            value = Unwrap(value);
            if (value.Type == VariantValueType.ObjectPath)
                return value.GetObjectPathAsString();
            if (value.Type == VariantValueType.String)
                return value.GetString();

            return string.Empty;
        }

        /// <summary>0 when it is missing.</summary>
        public static uint ReadUInt32(Dictionary<string, VariantValue> results, string key)
        {
            if (!results.TryGetValue(key, out VariantValue value))
                return 0;

            value = Unwrap(value);
            if (value.Type != VariantValueType.UInt32)
                return 0;

            return value.GetUInt32();
        }

        /// <summary>Start's streams, a(ua{sv}): each one's node, and the position and size the desktop gave.
        /// ex on 2 monitor answer:
        /// [
        ///  (41, { "id": "0", "position": (0, 0),    "size": (1920, 1080), "source_type": 1 }),
        ///  (42, { "id": "1", "position": (1920, 0), "size": (2560, 1440), "source_type": 1 })
        /// ]
        ///</summary>
        public static List<ScreenCastStream> ReadStreams(Dictionary<string, VariantValue> results)
        {
            List<ScreenCastStream> streams = new List<ScreenCastStream>();
            if (!results.TryGetValue("streams", out VariantValue value))
                return streams;

            value = Unwrap(value);
            for (int i = 0; i < value.Count; i++)
            {
                VariantValue item = Unwrap(value.GetItem(i));
                ScreenCastStream stream = new ScreenCastStream { NodeId = Unwrap(item.GetItem(0)).GetUInt32() };

                VariantValue properties = Unwrap(item.GetItem(1));
                for (int j = 0; j < properties.Count; j++)
                {
                    KeyValuePair<VariantValue, VariantValue> entry = properties.GetDictionaryEntry(j);
                    VariantValue property = Unwrap(entry.Value);

                    switch (Unwrap(entry.Key).GetString())
                    {
                        case "position":
                            stream.Position = new Point(Unwrap(property.GetItem(0)).GetInt32(), Unwrap(property.GetItem(1)).GetInt32());
                            break;
                        case "size":
                            stream.Size = new Size(Unwrap(property.GetItem(0)).GetInt32(), Unwrap(property.GetItem(1)).GetInt32());
                            break;
                        default:
                            break;
                    }
                }

                streams.Add(stream);
            }

            return streams;
        }

        /// <summary>The value inside however many variants wrap it.</summary>
        public static VariantValue Unwrap(VariantValue value)
        {
            while (value.Type == VariantValueType.Variant)
                value = value.GetVariantValue();

            return value;
        }
    }
}
