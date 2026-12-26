using Platform.Linux.Models;
using Platform.Linux.Tests.Browser;
using Platform.Linux.Tests.DBus;
using System.Drawing;
using System.Globalization;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.Elements
{
    /// <summary>
    /// A program on the fake accessibility bus. It says what is at a point as one made with its toolkit
    /// does, seen of GTK 3 and Electron and read in the sources of the others:
    /// "gtk", GTK 3, with the next part down, and with a notebook's page only where its tab is asked;
    /// "Qt" with the deepest;
    /// "Gecko", Firefox, with the deepest, and at its first question about a page with nothing;
    /// "Chromium" with the deepest short of its page, and asked of the page with the answer to the
    /// question before. Until it is asked for relations its window is empty.
    /// The two browsers are given the point in the screen's pixels.
    /// </summary>
    internal sealed class FakeProgram : IDisposable
    {
        private const string NODE_PATH = "/org/a11y/atspi/accessible/";
        private const string NULL_PATH = "/org/a11y/atspi/null";
        private const string UNKNOWN_OBJECT = "org.freedesktop.DBus.Error.UnknownObject";

        // AT-SPI's numbers for them.
        private const uint ROLE_PAGE_TAB = 37;
        private const uint ROLE_APPLICATION = 75;
        private const uint ROLE_DOCUMENT_WEB = 95;

        private readonly DBusConnection _connection;
        private readonly string _toolkit;
        private readonly int _scale;

        // By the last piece of their paths.
        private readonly Dictionary<string, FakePart> _parts = new Dictionary<string, FakePart>();

        private bool _isAwake;
        private bool _hasPages;
        private FakePart? _lastAnswer;

        private FakeProgram(string busAddress, string toolkit, int scale, FakePart[] windows)
        {
            _connection = new DBusConnection(busAddress);
            _toolkit = toolkit;
            _scale = scale;

            FakePart root = new FakePart { Role = ROLE_APPLICATION, Name = toolkit, Parts = windows.ToList() };
            _parts.Add("root", root);

            Stack<FakePart> waiting = new Stack<FakePart>([root]);
            while (waiting.Count > 0)
            {
                FakePart part = waiting.Pop();
                foreach (FakePart inside in part.Parts)
                {
                    inside.Parent = part;
                    _parts.Add(_parts.Count.ToString(CultureInfo.InvariantCulture), inside);
                    waiting.Push(inside);
                }
            }
        }

        /// <summary>How many times it was asked what is at a point.</summary>
        public int TimesAsked { get; private set; }

        /// <summary>The question at which its page is there. At the first there is none, and then an empty one without a name.</summary>
        public int PageComesAt { get; set; }

        /// <summary>The scale is its monitor's.</summary>
        public static async Task<FakeProgram> StartAsync(FakeAccessibility accessibility, string toolkit, int scale, params FakePart[] windows)
        {
            FakeProgram program = new FakeProgram(accessibility.BusAddress, toolkit, scale, windows);
            await program._connection.ConnectAsync();
            program._connection.AddMethodHandler(new PathHandler(NODE_PATH.TrimEnd('/'), true, program.Handle));
            accessibility.Programs.Add(program.NodeAt("root"));

            // Off the thread that reads the connection, which a test asking StepinFlow would block.
            await Task.Yield();
            return program;
        }

        public void Dispose()
        {
            _connection.Dispose();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Handle(MethodContext context)
        {
            string id = (context.Request.PathAsString ?? string.Empty).Substring(NODE_PATH.Length);
            if (!_parts.TryGetValue(id, out FakePart? part) || part.IsGone)
            {
                context.ReplyError(UNKNOWN_OBJECT, "No such object.");
                return;
            }

            Reader arguments = context.Request.GetBodyReader();
            switch (context.Request.MemberAsString)
            {
                case "GetRole":
                    AccessibilityReplies.Number(context, part.Role);
                    break;
                case "GetState":
                    AccessibilityReplies.States(context, part.States);
                    break;
                case "GetExtents":
                    AccessibilityReplies.Extents(context, ExtentsOf(part));
                    break;
                case "GetChildren" when _toolkit == "Chromium" && !_isAwake && id != "root":
                    AccessibilityReplies.Nodes(context, [new AccessibleNode { Path = NULL_PATH }]);
                    break;
                case "GetChildren":
                    IEnumerable<FakePart> parts = part.Parts.Where(x => x.Role != ROLE_DOCUMENT_WEB || PageComesAt == 0 || TimesAsked > 0);
                    AccessibilityReplies.Nodes(context, parts.Select(NodeOf).ToList());
                    break;
                case "GetRelationSet":
                    _isAwake = true;
                    AccessibilityReplies.Relations(context);
                    break;
                case "GetAccessibleAtPoint":
                    TimesAsked++;
                    AccessibilityReplies.Node(context, NodeOf(PartAt(part, new Point(arguments.ReadInt32(), arguments.ReadInt32()))));
                    break;
                case "GetText" when part.Text != null:
                    AccessibilityReplies.Text(context, part.Text);
                    break;
                case "Get":
                    arguments.ReadString();
                    AccessibilityReplies.Property(context, PropertyOf(part, arguments.ReadString()));
                    break;
                default:
                    context.ReplyUnknownMethodError();
                    break;
            }
        }

        private VariantValue PropertyOf(FakePart part, string name)
        {
            switch (name)
            {
                case "ToolkitName":
                    return _toolkit;
                case "Parent":
                    AccessibleNode parent = NodeOf(part.Parent);
                    return VariantValue.Struct(parent.BusName, new ObjectPath(parent.Path));
                default:
                    if (part.Role == ROLE_DOCUMENT_WEB && TimesAsked < PageComesAt)
                        return string.Empty;

                    return part.Name;
            }
        }

        // Chromium has a page and what is in it in the screen's pixels.
        private Rectangle ExtentsOf(FakePart part)
        {
            if (_toolkit != "Chromium" || !IsInPage(part))
                return part.Place;

            return new Rectangle(part.Place.X * _scale, part.Place.Y * _scale, part.Place.Width * _scale, part.Place.Height * _scale);
        }

        private FakePart? PartAt(FakePart asked, Point point)
        {
            switch (_toolkit)
            {
                case "Chromium":
                    return ChromiumPartAt(asked, new Point(point.X / _scale, point.Y / _scale));
                case "Gecko":
                    return FirefoxPartAt(asked, new Point(point.X / _scale, point.Y / _scale));
                case "Qt":
                    FakePart deepest = DeepestAt(asked, point);
                    return deepest == asked ? null : deepest;
                default:
                    return asked.Role == ROLE_PAGE_TAB ? asked.Parts.FirstOrDefault() : NextAt(asked, point);
            }
        }

        private FakePart? ChromiumPartAt(FakePart asked, Point point)
        {
            if (!_isAwake)
                return null;

            // The panel that lies over its page is as deep as its window goes.
            if (asked.Role != ROLE_DOCUMENT_WEB)
                return DeepestAt(asked, point);

            if (TimesAsked < PageComesAt)
                return asked;

            FakePart answer = _lastAnswer ?? asked;
            _lastAnswer = DeepestAt(asked, point);
            return answer;
        }

        private FakePart? FirefoxPartAt(FakePart asked, Point point)
        {
            FakePart deepest = DeepestAt(asked, point);
            if (!IsInPage(deepest) || _hasPages)
                return deepest;

            _hasPages = true;
            return null;
        }

        private static FakePart DeepestAt(FakePart part, Point point)
        {
            FakePart deepest = part;
            for (FakePart? next = part; next != null; next = NextAt(next, point))
                deepest = next;

            return deepest;
        }

        private static FakePart? NextAt(FakePart part, Point point)
        {
            return part.Parts.FindLast(x => x.Place.Contains(point));
        }

        private static bool IsInPage(FakePart part)
        {
            for (FakePart? around = part; around != null; around = around.Parent)
            {
                if (around.Role == ROLE_DOCUMENT_WEB)
                    return true;
            }

            return false;
        }

        private AccessibleNode NodeOf(FakePart? part)
        {
            if (part == null)
                return new AccessibleNode { Path = NULL_PATH };

            return NodeAt(_parts.Single(x => x.Value == part).Key);
        }

        private AccessibleNode NodeAt(string id)
        {
            return new AccessibleNode { BusName = _connection.UniqueName ?? string.Empty, Path = NODE_PATH + id };
        }
    }
}
