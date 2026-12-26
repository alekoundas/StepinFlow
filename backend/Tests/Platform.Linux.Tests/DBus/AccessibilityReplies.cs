using Platform.Linux.Models;
using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.DBus
{
    /// <summary>What a program on the accessibility bus answers with, in AT-SPI's shapes.</summary>
    internal static class AccessibilityReplies
    {
        public static void Text(MethodContext context, string value)
        {
            using MessageWriter writer = context.CreateReplyWriter("s");
            writer.WriteString(value);
            context.Reply(writer.CreateMessage());
        }

        public static void Number(MethodContext context, uint value)
        {
            using MessageWriter writer = context.CreateReplyWriter("u");
            writer.WriteUInt32(value);
            context.Reply(writer.CreateMessage());
        }

        public static void Whether(MethodContext context, bool value)
        {
            using MessageWriter writer = context.CreateReplyWriter("b");
            writer.WriteBool(value);
            context.Reply(writer.CreateMessage());
        }

        public static void Property(MethodContext context, VariantValue value)
        {
            using MessageWriter writer = context.CreateReplyWriter("v");
            writer.WriteVariant(value);
            context.Reply(writer.CreateMessage());
        }

        public static void Node(MethodContext context, AccessibleNode node)
        {
            using MessageWriter writer = context.CreateReplyWriter("(so)");
            writer.WriteStructureStart();
            writer.WriteString(node.BusName);
            writer.WriteObjectPath(node.Path);
            context.Reply(writer.CreateMessage());
        }

        public static void Nodes(MethodContext context, IReadOnlyList<AccessibleNode> nodes)
        {
            using MessageWriter writer = context.CreateReplyWriter("a(so)");
            ArrayStart list = writer.WriteArrayStart(DBusType.Struct);
            foreach (AccessibleNode node in nodes)
            {
                writer.WriteStructureStart();
                writer.WriteString(node.BusName);
                writer.WriteObjectPath(node.Path);
            }
            writer.WriteArrayEnd(list);
            context.Reply(writer.CreateMessage());
        }

        /// <summary>None, which is what a fake has to say of them.</summary>
        public static void Relations(MethodContext context)
        {
            using MessageWriter writer = context.CreateReplyWriter("a(ua(so))");
            ArrayStart list = writer.WriteArrayStart(DBusType.Struct);
            writer.WriteArrayEnd(list);
            context.Reply(writer.CreateMessage());
        }

        /// <summary>Two words of 32 bits, a bit for each state.</summary>
        public static void States(MethodContext context, IReadOnlyList<int> states)
        {
            uint[] words = new uint[2];
            foreach (int state in states)
                words[state / 32] |= 1u << (state % 32);

            using MessageWriter writer = context.CreateReplyWriter("au");
            writer.WriteArray(words);
            context.Reply(writer.CreateMessage());
        }

        public static void Extents(MethodContext context, Rectangle bounds)
        {
            using MessageWriter writer = context.CreateReplyWriter("(iiii)");
            writer.WriteStructureStart();
            writer.WriteInt32(bounds.X);
            writer.WriteInt32(bounds.Y);
            writer.WriteInt32(bounds.Width);
            writer.WriteInt32(bounds.Height);
            context.Reply(writer.CreateMessage());
        }
    }
}
