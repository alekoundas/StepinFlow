using Platform.Linux.Tests.DBus;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.Input
{
    /// <summary>
    /// Stands where KWin's keyboard layouts stand, on a test's bus: org.kde.keyboard, as KWin's
    /// keyboard_layout.cpp answers it.
    /// </summary>
    public sealed class FakeKdeKeyboard : IPathMethodHandler, IDisposable
    {
        private readonly DBusConnection _connection;

        private FakeKdeKeyboard(string busAddress)
        {
            _connection = new DBusConnection(busAddress);
        }

        /// <summary>The layout that types.</summary>
        public int Layout { get; set; }

        /// <summary>What its answers wait for. On something that never ends it is stuck.</summary>
        public Task AnswersAfter { get; set; } = Task.CompletedTask;

        public string Path
        {
            get { return "/Layouts"; }
        }

        public bool HandlesChildPaths
        {
            get { return false; }
        }

        public static async Task<FakeKdeKeyboard> StartAsync(TestBus bus)
        {
            FakeKdeKeyboard keyboard = new FakeKdeKeyboard(bus.Address);
            await keyboard._connection.ConnectAsync();
            keyboard._connection.AddMethodHandler(keyboard);
            await keyboard._connection.RequestNameAsync("org.kde.keyboard", RequestNameOptions.None);

            // Off the thread that reads the connection, which a test asking StepinFlow would block.
            await Task.Yield();
            return keyboard;
        }

        public async ValueTask HandleMethodAsync(MethodContext context)
        {
            await AnswersAfter;

            if ($"{context.Request.InterfaceAsString}.{context.Request.MemberAsString}" == "org.kde.KeyboardLayouts.getLayout")
                ReplyUInt32(context, (uint)Layout);
            else
                context.ReplyUnknownMethodError();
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
    }
}
