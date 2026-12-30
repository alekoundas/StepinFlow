using Platform.Linux.DBus;
using Platform.Linux.Tests.RemoteDesktop;
using Tmds.DBus.Protocol;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.DBus
{
    /// <summary>An open session's end, whoever ends it, with <see cref="FakeRemoteDesktop"/> for the desktop.</summary>
    public sealed class DBusSessionTests
    {
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        private readonly TaskCompletionSource<string> _ended = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        [Fact]
        public async Task The_desktop_ending_it_is_told()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            using DBusConnection connection = await ConnectAsync(bus);
            using IDisposable watch = await DBusSession.WatchClosedAsync(connection, FakeRemoteDesktop.SESSION, _ended.SetResult);

            desktop.EndSession();

            (await _ended.Task.WaitAsync(LONG_ENOUGH, Ct)).ShouldBe("The desktop ended StepinFlow's access: someone stopped it there, or the screen was locked.");
        }

        [Fact]
        public async Task So_is_its_connection_closing()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            DBusConnection connection = await ConnectAsync(bus);
            using IDisposable watch = await DBusSession.WatchClosedAsync(connection, FakeRemoteDesktop.SESSION, _ended.SetResult);

            connection.Dispose();

            (await _ended.Task.WaitAsync(LONG_ENOUGH, Ct)).ShouldBe("The connection to the desktop closed.");
        }

        [Fact]
        public async Task So_is_the_desktop_s_service_going()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            using DBusConnection connection = await ConnectAsync(bus);
            using IDisposable watch = await DBusSession.WatchClosedAsync(connection, FakeRemoteDesktop.SESSION, _ended.SetResult);

            desktop.Dispose();

            (await _ended.Task.WaitAsync(LONG_ENOUGH, Ct)).ShouldBe("The connection to the desktop closed.");
        }

        [Fact]
        public async Task So_is_the_whole_bus_going()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            using DBusConnection connection = await ConnectAsync(bus);
            using IDisposable watch = await DBusSession.WatchClosedAsync(connection, FakeRemoteDesktop.SESSION, _ended.SetResult);

            await bus.CrashAsync();

            (await _ended.Task.WaitAsync(LONG_ENOUGH, Ct)).ShouldBe("The connection to the desktop closed.");
        }

        [Fact]
        public async Task The_desktop_hears_StepinFlow_end_it()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            using DBusConnection connection = await ConnectAsync(bus);

            DBusSession.Close(connection, FakeRemoteDesktop.SESSION);

            SpinWait.SpinUntil(() => desktop.Closed().Count > 0, LONG_ENOUGH).ShouldBeTrue();
            desktop.Closed().ShouldBe(["the session"]);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static async Task<DBusConnection> ConnectAsync(TestBus bus)
        {
            DBusConnection connection = new DBusConnection(bus.Address);
            await connection.ConnectAsync();

            // Off the thread that reads the connection, which a test asking the desktop would block.
            await Task.Yield();
            return connection;
        }
    }
}
