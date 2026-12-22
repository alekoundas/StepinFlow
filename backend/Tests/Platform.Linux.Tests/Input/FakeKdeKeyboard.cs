using Platform.Linux.Tests.DBus;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.Input
{
    /// <summary>
    /// Stands where KWin's keyboard layouts stand, on a test's bus: org.kde.keyboard, as KWin's
    /// keyboard_layout.cpp answers it, which switches before it answers.
    /// </summary>
    public sealed class FakeKdeKeyboard : IPathMethodHandler, IDisposable
    {
        private readonly DBusConnection _connection;

        private FakeKdeKeyboard(string busAddress, int layoutCount)
        {
            _connection = new DBusConnection(busAddress);
            LayoutCount = layoutCount;
        }

        public int LayoutCount { get; }

        /// <summary>The layout that types.</summary>
        public int Layout { get; private set; }

        public string Path
        {
            get { return "/Layouts"; }
        }

        public bool HandlesChildPaths
        {
            get { return false; }
        }

        public static async Task<FakeKdeKeyboard> StartAsync(TestBus bus, int layoutCount)
        {
            FakeKdeKeyboard keyboard = new FakeKdeKeyboard(bus.Address, layoutCount);
            await keyboard._connection.ConnectAsync();
            keyboard._connection.AddMethodHandler(keyboard);
            await keyboard._connection.RequestNameAsync("org.kde.keyboard", RequestNameOptions.None);

            // Off the thread that reads the connection, which a test asking StepinFlow would block.
            await Task.Yield();
            return keyboard;
        }

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            switch ($"{context.Request.InterfaceAsString}.{context.Request.MemberAsString}")
            {
                case "org.kde.KeyboardLayouts.getLayout":
                    ReplyUInt32(context, (uint)Layout);
                    break;

                // False for a layout the keymap does not have, which changes nothing.
                case "org.kde.KeyboardLayouts.setLayout":
                    uint layout = context.Request.GetBodyReader().ReadUInt32();
                    if (layout < LayoutCount)
                        Layout = (int)layout;

                    ReplyBool(context, layout < LayoutCount);
                    break;

                default:
                    context.ReplyUnknownMethodError();
                    break;
            }

            return ValueTask.CompletedTask;
        }

        public void Dispose()
        {
            _connection.Dispose();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static void ReplyUInt32(MethodContext context, uint value)
        {
            using MessageWriter writer = context.CreateReplyWriter("u");
            writer.WriteUInt32(value);
            context.Reply(writer.CreateMessage());
        }

        private static void ReplyBool(MethodContext context, bool value)
        {
            using MessageWriter writer = context.CreateReplyWriter("b");
            writer.WriteBool(value);
            context.Reply(writer.CreateMessage());
        }
    }
}
