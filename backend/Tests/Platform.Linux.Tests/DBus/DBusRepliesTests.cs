using Platform.Linux.DBus;
using Platform.Linux.Models;
using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.DBus
{
    public sealed class DBusRepliesTests
    {
        [Fact]
        public void A_session_handle_reads_as_a_string_or_an_object_path()
        {
            Dictionary<string, VariantValue> asString = new Dictionary<string, VariantValue>
            {
                ["session_handle"] = VariantValue.String("/org/freedesktop/portal/desktop/session/1_42/a"),
            };
            Dictionary<string, VariantValue> asPath = new Dictionary<string, VariantValue>
            {
                ["session_handle"] = VariantValue.ObjectPath(new ObjectPath("/org/freedesktop/portal/desktop/session/1_42/a")),
            };

            DBusReplies.ReadText(asString, "session_handle").ShouldBe("/org/freedesktop/portal/desktop/session/1_42/a");
            DBusReplies.ReadText(asPath, "session_handle").ShouldBe("/org/freedesktop/portal/desktop/session/1_42/a");
        }

        [Fact]
        public void What_the_desktop_left_out_reads_as_empty()
        {
            Dictionary<string, VariantValue> results = new Dictionary<string, VariantValue>();

            DBusReplies.ReadText(results, "restore_token").ShouldBeEmpty();
            DBusReplies.ReadUInt32(results, "devices").ShouldBe(0u);
            DBusReplies.ReadStreams(results).ShouldBeEmpty();
        }

        [Fact]
        public void What_is_of_another_kind_than_expected_reads_as_empty_too()
        {
            Dictionary<string, VariantValue> results = new Dictionary<string, VariantValue>
            {
                ["restore_token"] = VariantValue.UInt32(7),
                ["devices"] = VariantValue.String("3"),
            };

            DBusReplies.ReadText(results, "restore_token").ShouldBeEmpty();
            DBusReplies.ReadUInt32(results, "devices").ShouldBe(0u);
        }

        [Fact]
        public void A_value_inside_variants_is_unwrapped()
        {
            Dictionary<string, VariantValue> results = new Dictionary<string, VariantValue>
            {
                ["devices"] = VariantValue.Variant(VariantValue.Variant(VariantValue.UInt32(3))),
            };

            DBusReplies.ReadUInt32(results, "devices").ShouldBe(3u);
        }

        [Fact]
        public void Each_stream_has_its_node_id_position_and_size()
        {
            Dict<string, VariantValue> properties = new Dict<string, VariantValue>
            {
                ["id"] = VariantValue.String("1"),
                ["position"] = VariantValue.Struct(VariantValue.Int32(1920), VariantValue.Int32(0)),
                ["size"] = VariantValue.Struct(VariantValue.Int32(1280), VariantValue.Int32(720)),
                ["source_type"] = VariantValue.UInt32(1),
            };
            Dictionary<string, VariantValue> results = new Dictionary<string, VariantValue>
            {
                ["streams"] = VariantValue.ArrayOfVariant(new VariantValue[] { VariantValue.Struct(VariantValue.UInt32(41), properties.AsVariantValue()) }),
            };

            ScreenCastStream stream = DBusReplies.ReadStreams(results).ShouldHaveSingleItem();

            stream.NodeId.ShouldBe(41u);
            stream.Position.ShouldBe(new Point(1920, 0));
            stream.Size.ShouldBe(new Size(1280, 720));
        }

        [Fact]
        public void A_stream_the_desktop_gave_no_place_has_none()
        {
            Dictionary<string, VariantValue> results = new Dictionary<string, VariantValue>
            {
                ["streams"] = VariantValue.ArrayOfVariant(new VariantValue[] { VariantValue.Struct(VariantValue.UInt32(41), new Dict<string, VariantValue>().AsVariantValue()) }),
            };

            ScreenCastStream stream = DBusReplies.ReadStreams(results).ShouldHaveSingleItem();

            stream.Position.ShouldBeNull();
            stream.Size.ShouldBeNull();
        }
    }
}
