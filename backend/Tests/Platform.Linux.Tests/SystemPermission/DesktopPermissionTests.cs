using Core.Enums;
using Core.Models.Dtos;
using Core.Paths;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.SystemPermission;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Tests.RemoteDesktop;
using Tests.Shared;
using Tmds.DBus.Protocol;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>
    /// Desktop control's row on Home's card, with <see cref="FakeRemoteDesktop"/> for the desktop.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class DesktopPermissionTests : IDisposable
    {
        private const string ENDED_ON_THE_DESKTOP = "The desktop ended StepinFlow's access: someone stopped it there, or the screen was locked.";
        private const string WHILE_AWAY = "The desktop lets no program see the screen or press keys while it is locked or blank, or another account is using it.";

        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        // It looks each second whether they are back.
        private static readonly TimeSpan PAST_THE_NEXT_LOOK = TimeSpan.FromMilliseconds(1300);

        private readonly TestEnvironment _environment = new TestEnvironment();
        private readonly PathService _paths = new PathService(Directory.CreateTempSubdirectory("sflw-desktop-").FullName);
        private readonly DesktopPermissionToken _token;
        private int _timesSaid;

        public DesktopPermissionTests()
        {
            _token = new DesktopPermissionToken(_paths);
            _environment.SetDesktop("wayland", "KDE");
        }

        public void Dispose()
        {
            _environment.Dispose();
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }


        // ================================================================
        // Requesting and stopping it
        // ================================================================

        [Fact]
        public async Task Allowed_it_is_on_until_it_is_stopped_on_Home()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session);

            permission.Request().ShouldBeTrue();
            ShouldTurnOn(permission);
            permission.GetStatus().Message.ShouldBeEmpty();
            permission.Request().ShouldBeFalse();
            _token.Read().ShouldBe("for-next-time");

            permission.Stop().ShouldBeTrue();
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
            permission.GetStatus().Message.ShouldBeEmpty();
            permission.Stop().ShouldBeFalse();
            SpinWait.SpinUntil(() => desktop.Service.Closed().Contains("the session"), LONG_ENOUGH).ShouldBeTrue();
            SpinWait.SpinUntil(() => _timesSaid == 3, LONG_ENOUGH).ShouldBeTrue();

            // So the next request shows the desktop's dialog again.
            _token.Read().ShouldBeEmpty();
        }

        [Fact]
        public async Task A_request_waits_for_the_person_and_closing_StepinFlow_ends_it()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.PersonAnswersAfter = Task.Delay(Timeout.Infinite, Ct);
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session);

            permission.Request().ShouldBeTrue();
            SpinWait.SpinUntil(() => desktop.Asked().Contains("Start"), LONG_ENOUGH).ShouldBeTrue();

            permission.GetStatus().State.ShouldBe(PermissionStateEnum.WAITING);
            permission.Request().ShouldBeFalse();
            permission.Stop().ShouldBeFalse();

            session.Dispose();
            Settled(permission).Message.ShouldBe("StepinFlow closed before desktop control was granted.");
        }

        [Fact]
        public async Task A_refusal_is_told_and_it_can_be_requested_again()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.Answer = 1;
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session);

            permission.Request().ShouldBeTrue();
            Settled(permission).Message.ShouldBe("Access was refused in the desktop's dialog.");
            SpinWait.SpinUntil(() => _timesSaid == 2, LONG_ENOUGH).ShouldBeTrue();

            desktop.PersonAnswersAfter = Task.Delay(Timeout.Infinite, Ct);
            permission.Request().ShouldBeTrue();
            SpinWait.SpinUntil(() => desktop.Asked().Count(x => x == "Start") == 2, LONG_ENOUGH).ShouldBeTrue();
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.WAITING);
            permission.GetStatus().Message.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_desktop_that_goes_while_it_asks_is_told_and_it_can_be_requested_again()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.PersonAnswersAfter = Task.Delay(Timeout.Infinite, Ct);
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session);

            permission.Request().ShouldBeTrue();
            await desktop.Asking.WaitAsync(LONG_ENOUGH, Ct);
            desktop.Dispose();
            Settled(permission).Message.ShouldBe("The connection to the desktop closed.");

            using FakeRemoteDesktop startedAgain = await FakeRemoteDesktop.StartAsync(bus.Address);
            permission.Request().ShouldBeTrue();
            SpinWait.SpinUntil(() => startedAgain.Asked().Contains("Start"), LONG_ENOUGH).ShouldBeTrue();
        }

        [Fact]
        public void Until_it_is_requested_it_is_off_and_a_stop_changes_nothing()
        {
            _token.Save("kept");
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session);

            permission.Stop().ShouldBeFalse();
            permission.StopWaitingForReturn();

            permission.GetStatus().State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
            permission.GetStatus().Message.ShouldBeEmpty();
            _token.Read().ShouldBe("kept");
            _timesSaid.ShouldBe(0);
        }

        [Fact]
        public void Where_it_is_unsupported_it_says_why_and_asks_nothing()
        {
            _environment.SetDesktop("x11", "KDE");
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session);

            permission.Request().ShouldBeFalse();

            permission.GetStatus().State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            permission.GetStatus().Message.ShouldBe(session.UnsupportedReason());
            _timesSaid.ShouldBe(0);
        }


        // ================================================================
        // Once the desktop ends it
        // ================================================================

        // Someone who locks the screen within two seconds is taken to have left, but not one who does later.
        [Fact]
        public async Task Ended_by_someone_at_the_screen_it_is_off_with_why_and_stays_off()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session, logind.BusAddress);
            permission.Request();
            ShouldTurnOn(permission);

            desktop.Service.EndSession();
            ShouldSay(permission, ENDED_ON_THE_DESKTOP);

            await Task.Delay(TimeSpan.FromSeconds(2.5), Ct);
            logind.IsLocked = true;
            SpinWait.SpinUntil(() => permission.GetStatus().Message != ENDED_ON_THE_DESKTOP, PAST_THE_NEXT_LOOK).ShouldBeFalse();
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
        }

        // GNOME ends it with every lock, and KDE as another account takes the screen.
        [Fact]
        public async Task Ended_as_they_leave_it_says_so_and_turns_on_by_itself_once_they_are_back()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session, logind.BusAddress);
            permission.Request();
            ShouldTurnOn(permission);

            Leave(logind, desktop, permission);
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
            SpinWait.SpinUntil(() => WhyNoScreen(session) == WHILE_AWAY, LONG_ENOUGH).ShouldBeTrue();

            logind.IsLocked = false;
            ShouldTurnOn(permission);
            WhyNoScreen(session).ShouldBeEmpty();

            // Without the dialog, which the last answer stands in for.
            desktop.Service.Asked().ShouldContain("SelectDevices persist_mode=2 restore_token=for-next-time types=3");
        }

        [Fact]
        public async Task Requested_and_stopped_meanwhile_it_stays_off_once_they_are_back()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session, logind.BusAddress);
            permission.Request();
            ShouldTurnOn(permission);
            Leave(logind, desktop, permission);

            permission.Request().ShouldBeTrue();
            ShouldTurnOn(permission);
            permission.Stop().ShouldBeTrue();
            logind.IsLocked = false;

            ShouldStayOff(permission);
        }

        [Fact]
        public async Task StepinFlow_closing_ends_the_wait_for_them()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session, logind.BusAddress);
            permission.Request();
            ShouldTurnOn(permission);
            Leave(logind, desktop, permission);

            permission.StopWaitingForReturn();
            logind.IsLocked = false;

            ShouldStayOff(permission);
        }

        // Without a system bus nobody knows whether the person left.
        [Fact]
        public async Task A_desktop_that_crashes_turns_it_off_with_why_and_it_can_be_requested_again()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session);
            permission.Request();
            ShouldTurnOn(permission);

            desktop.Service.Dispose();
            ShouldSay(permission, "The connection to the desktop closed.");
            ShouldStayOff(permission);

            using FakeRemoteDesktop startedAgain = await FakeRemoteDesktop.StartAsync(desktop.Bus.Address);
            startedAgain.PipeWire = desktop.PipeWire;
            startedAgain.Monitors.AddRange(desktop.Monitors);
            permission.Request().ShouldBeTrue();
            ShouldTurnOn(permission);
        }

        // The desktop says nothing of it, so the next screenshot finds out.
        [Fact]
        public async Task An_unplugged_monitor_turns_it_off_with_why_and_the_next_request_shares_the_one_that_is_left()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48), TestPicture.Colours(100, 60));
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            DesktopPermission permission = PermissionOf(session);
            permission.Request();
            ShouldTurnOn(permission);

            desktop.Monitors[1].Dispose();
            desktop.Service.Monitors.RemoveAt(1);
            SpinWait.SpinUntil(() => WhyNoScreen(session).Length > 0, LONG_ENOUGH).ShouldBeTrue();
            ShouldSay(permission, "The screen's stream failed: The desktop stopped sharing a monitor.");

            permission.Request().ShouldBeTrue();
            ShouldTurnOn(permission);
            session.Streams().Monitors().Count.ShouldBe(1);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private DesktopPermission PermissionOf(RemoteDesktopSession session, string? systemBus = null)
        {
            return new DesktopPermission(session, _token, new PersonPresence(TimeProvider.System, systemBus), () => _timesSaid++);
        }

        private static void ShouldTurnOn(DesktopPermission permission)
        {
            SpinWait.SpinUntil(() => permission.GetStatus().State == PermissionStateEnum.GRANTED, LONG_ENOUGH).ShouldBeTrue(permission.GetStatus().Message);
        }

        private static void ShouldStayOff(DesktopPermission permission)
        {
            SpinWait.SpinUntil(() => permission.GetStatus().State != PermissionStateEnum.NOT_GRANTED, PAST_THE_NEXT_LOOK).ShouldBeFalse();
        }

        private static void ShouldSay(DesktopPermission permission, string message)
        {
            SpinWait.SpinUntil(() => permission.GetStatus().Message == message, LONG_ENOUGH).ShouldBeTrue();
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
        }

        // As the lock of the screen does. After it has looked whether they left, and once whether they are back.
        private static void Leave(FakeLogind logind, AllowedDesktop desktop, DesktopPermission permission)
        {
            logind.IsLocked = true;
            desktop.Service.EndSession();
            ShouldSay(permission, WHILE_AWAY);
            SpinWait.SpinUntil(() => logind.TimesTold >= 2, LONG_ENOUGH).ShouldBeTrue();
        }

        // What a flow's next screenshot says. Empty when it gets one.
        private static string WhyNoScreen(RemoteDesktopSession session)
        {
            try
            {
                session.Streams().Monitors();
                return string.Empty;
            }
            catch (InvalidOperationException ex)
            {
                return ex.Message;
            }
        }

        // Once the desktop has answered, whatever the answer.
        private static PermissionStatusDto Settled(DesktopPermission permission)
        {
            SpinWait.SpinUntil(() => permission.GetStatus().State != PermissionStateEnum.WAITING, LONG_ENOUGH).ShouldBeTrue();
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
            return permission.GetStatus();
        }
    }
}
