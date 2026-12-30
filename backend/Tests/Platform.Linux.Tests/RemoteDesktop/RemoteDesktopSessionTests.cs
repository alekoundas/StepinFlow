using Core.Enums;
using Core.Models.Business;
using Core.Paths;
using Microsoft.Extensions.Time.Testing;
using Platform.Linux.Input;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Screen;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Tests.Screen;
using System.Collections.Concurrent;
using System.Drawing;
using Tests.Shared;
using Tmds.DBus.Protocol;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.RemoteDesktop
{
    /// <summary>
    /// The session that screenshots and presses share, with <see cref="FakeRemoteDesktop"/> for the desktop.
    /// Until a test needs the session open that has no screen to share, so an allowed one ends there.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class RemoteDesktopSessionTests : IDisposable
    {
        private const string UNTIL_ALLOWED = " StepinFlow cannot see the screen or press keys until it is allowed on Home.";
        private const string OFF = "Desktop control is off." + UNTIL_ALLOWED;
        private const string NO_SCREEN = "There is no PipeWire here.";
        private const string ENDED_ON_THE_DESKTOP = "The desktop ended StepinFlow's access: someone stopped it there, or the screen was locked.";

        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan A_MOMENT = TimeSpan.FromMilliseconds(300);
        private static readonly RawImage NOTHING_YET = new RawImage { Width = 64, Height = 48 };

        private readonly TestEnvironment _environment = new TestEnvironment();
        private readonly PathService _paths = new PathService(Directory.CreateTempSubdirectory("sflw-session-").FullName);
        private readonly DesktopPermissionToken _token;
        private readonly ConcurrentQueue<string> _ended = new ConcurrentQueue<string>();

        public RemoteDesktopSessionTests()
        {
            _token = new DesktopPermissionToken(_paths);
        }

        public void Dispose()
        {
            _environment.Dispose();
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }


        // ================================================================
        // Asking the person
        // ================================================================

        [Fact]
        public async Task The_desktop_is_asked_for_the_keyboard_the_mouse_and_the_monitors_at_once()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            using RemoteDesktopSession session = SessionOn("KDE");

            (await WhyNotOpenAsync(session)).ShouldContain(NO_SCREEN);

            desktop.Asked().ShouldBe(
            [
                "Register com.AlexPs.Stepinflow",
                "CreateSession",
                "SelectDevices persist_mode=2 types=3",
                "SelectSources cursor_mode=4 multiple=yes types=1",
                "Start",
                "OpenPipeWireRemote",
            ]);
        }

        // Painted on them, it would be in every template image.
        [Theory]
        [InlineData(7, "cursor_mode=4")]
        [InlineData(3, "cursor_mode=1")]
        [InlineData(0, "cursor_mode=1")]
        public async Task The_pointer_comes_beside_the_screenshots_or_not_at_all(uint cursorModes, string expected)
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.CursorModes = cursorModes;
            using RemoteDesktopSession session = SessionOn("KDE");

            await WhyNotOpenAsync(session);

            desktop.Asked().ShouldContain(x => x.StartsWith("SelectSources", StringComparison.Ordinal) && x.Contains(expected, StringComparison.Ordinal));
        }

        [Fact]
        public async Task A_desktop_too_old_to_be_told_the_program_is_asked_all_the_same()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.TakesProgramIds = false;
            using RemoteDesktopSession session = SessionOn("KDE");

            (await WhyNotOpenAsync(session)).ShouldContain(NO_SCREEN);
        }


        // ================================================================
        // The person's answer
        // ================================================================

        [Fact]
        public async Task An_answer_stands_in_for_the_dialog_next_time()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            using RemoteDesktopSession session = SessionOn("KDE");

            await WhyNotOpenAsync(session);
            _token.Read().ShouldBe("for-next-time");

            desktop.NewToken = "for-the-time-after";
            await WhyNotOpenAsync(session);

            desktop.Asked().ShouldContain("SelectDevices persist_mode=2 restore_token=for-next-time types=3");
            _token.Read().ShouldBe("for-the-time-after");
        }

        [Theory]
        [InlineData(1, "Access was refused in the desktop's dialog.")]
        [InlineData(2, "The desktop ended the request for access.")]
        public async Task Another_answer_is_told_and_what_stood_in_for_the_dialog_is_forgotten(uint answer, string expected)
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.Answer = answer;
            _token.Save("used-up");
            using RemoteDesktopSession session = SessionOn("KDE");

            (await WhyNotOpenAsync(session)).ShouldBe(expected);

            _token.Read().ShouldBeEmpty();
            SpinWait.SpinUntil(() => desktop.Closed().Contains("the session"), LONG_ENOUGH).ShouldBeTrue();
        }

        // Kept, it would come back at every start without the dialog that can change it.
        [Theory]
        [InlineData("KDE", 1, "but not use the mouse. Press Request, and allow the mouse in the dialog.")]
        [InlineData("KDE", 2, "but not use the keyboard. Press Request, and allow the keyboard in the dialog.")]
        [InlineData("GNOME", 0, "but not use the keyboard and mouse. Press Request, and turn on Allow Remote Interaction in the dialog.")]
        public async Task Half_an_answer_is_told_and_not_kept(string named, uint devices, string expected)
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.Devices = devices;
            _token.Save("used-up");
            using RemoteDesktopSession session = SessionOn(named);

            (await WhyNotOpenAsync(session)).ShouldEndWith(expected);

            _token.Read().ShouldBeEmpty();
            desktop.Asked().ShouldNotContain("OpenPipeWireRemote");
        }

        [Fact]
        public async Task Cancelling_takes_the_dialog_away()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.PersonAnswersAfter = Task.Delay(Timeout.Infinite, Ct);
            using RemoteDesktopSession session = SessionOn("KDE");
            using CancellationTokenSource cancel = new CancellationTokenSource();

            Task opening = session.OpenAsync(_ended.Enqueue, cancel.Token);
            SpinWait.SpinUntil(() => desktop.Asked().Contains("Start"), LONG_ENOUGH).ShouldBeTrue();
            await cancel.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(() => opening.WaitAsync(LONG_ENOUGH, Ct));
            SpinWait.SpinUntil(() => desktop.Closed().Contains("the dialog"), LONG_ENOUGH).ShouldBeTrue();
        }

        [Fact]
        public async Task Closing_StepinFlow_takes_the_dialog_away_too()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.PersonAnswersAfter = Task.Delay(Timeout.Infinite, Ct);
            RemoteDesktopSession session = SessionOn("KDE");

            Task opening = session.OpenAsync(_ended.Enqueue, Ct);
            SpinWait.SpinUntil(() => desktop.Asked().Contains("Start"), LONG_ENOUGH).ShouldBeTrue();
            session.Dispose();

            await Should.ThrowAsync<OperationCanceledException>(() => opening.WaitAsync(LONG_ENOUGH, Ct));
            SpinWait.SpinUntil(() => desktop.Closed().Contains("the dialog"), LONG_ENOUGH).ShouldBeTrue();
        }


        // ================================================================
        // What can go wrong meanwhile
        // ================================================================

        [Fact]
        public async Task A_desktop_without_the_service_is_told()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using RemoteDesktopSession session = SessionOn("KDE");

            (await WhyNotOpenAsync(session)).ShouldBe("This desktop cannot grant access to the screen and input: its xdg-desktop-portal service is missing.");
        }

        [Theory]
        [InlineData(0, 5)]
        [InlineData(2, 0)]
        public async Task So_is_one_that_has_half_of_it(uint remoteDesktopVersion, uint screenCastVersion)
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.RemoteDesktopVersion = remoteDesktopVersion;
            desktop.ScreenCastVersion = screenCastVersion;
            using RemoteDesktopSession session = SessionOn("KDE");

            (await WhyNotOpenAsync(session)).ShouldContain("cannot grant access to the screen and input");

            desktop.Asked().ShouldBe(["Register com.AlexPs.Stepinflow"]);
        }

        // As on a PC where a part of PipeWire was never installed.
        [Fact]
        public async Task Where_PipeWire_is_without_its_settings_it_is_told()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = SessionOn("KDE");
            _environment.Set("PIPEWIRE_CONFIG_DIR", "/nowhere");

            (await WhyNotOpenAsync(session)).ShouldBe("PipeWire could not be reached for the screen: PipeWire's loop could not start.");

            await ShouldLeaveNothingAsync(desktop);
        }

        // Its service alone, as when it crashes, or the whole bus with it.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task A_desktop_that_goes_while_the_person_is_asked_is_told(bool isWholeBus)
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.PersonAnswersAfter = Task.Delay(Timeout.Infinite, Ct);
            using RemoteDesktopSession session = SessionOn("KDE");

            Task opening = session.OpenAsync(_ended.Enqueue, Ct);
            await desktop.Asking.WaitAsync(LONG_ENOUGH, Ct);
            if (isWholeBus)
                await bus.CrashAsync();
            else
                desktop.Dispose();

            Exception failure = await Should.ThrowAsync<InvalidOperationException>(() => opening.WaitAsync(LONG_ENOUGH, Ct));
            failure.Message.ShouldBe("The connection to the desktop closed.");
        }

        [Fact]
        public async Task One_that_did_not_open_leaves_no_connection_behind()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            using RemoteDesktopSession session = SessionOn("KDE");

            await WhyNotOpenAsync(session);

            await ShouldLeaveNoConnectionAsync(bus);
        }

        // Whoever is opening it hears of it there.
        [Fact]
        public async Task One_that_the_desktop_ends_while_it_opens_was_never_open()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            TaskCompletionSource answer = new TaskCompletionSource();
            desktop.PersonAnswersAfter = answer.Task;
            using RemoteDesktopSession session = SessionOn("KDE");

            Task opening = session.OpenAsync(_ended.Enqueue, Ct);
            SpinWait.SpinUntil(() => desktop.Asked().Contains("Start"), LONG_ENOUGH).ShouldBeTrue();
            desktop.EndSession();
            answer.SetResult();

            (await Should.ThrowAsync<Exception>(() => opening.WaitAsync(LONG_ENOUGH, Ct))).Message.ShouldContain(NO_SCREEN);
            session.Close().ShouldBeFalse();
            _ended.ShouldBeEmpty();
        }

        [Fact]
        public async Task Nor_was_one_it_ends_before_the_first_pictures()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(NOTHING_YET);
            using RemoteDesktopSession session = SessionOn("KDE");

            Task opening = session.OpenAsync(_ended.Enqueue, Ct);
            SpinWait.SpinUntil(desktop.Monitors[0].IsWatched, LONG_ENOUGH).ShouldBeTrue();
            desktop.Service.EndSession();
            await Task.Delay(A_MOMENT, Ct);
            desktop.Monitors[0].Show(TestPicture.Colours(64, 48));

            (await Should.ThrowAsync<InvalidOperationException>(() => opening.WaitAsync(LONG_ENOUGH, Ct))).Message.ShouldBe(ENDED_ON_THE_DESKTOP);
            ShouldAllThrow(session, OFF);
            _ended.ShouldBeEmpty();
            await ShouldLeaveNothingAsync(desktop);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Cancelling_or_closing_StepinFlow_before_the_first_pictures_lets_go_of_everything(bool isClosing)
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(NOTHING_YET);
            using RemoteDesktopSession session = SessionOn("KDE");
            using CancellationTokenSource cancel = new CancellationTokenSource();

            Task opening = session.OpenAsync(_ended.Enqueue, cancel.Token);
            SpinWait.SpinUntil(desktop.Monitors[0].IsWatched, LONG_ENOUGH).ShouldBeTrue();
            if (isClosing)
                session.Dispose();
            else
                await cancel.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(() => opening.WaitAsync(LONG_ENOUGH, Ct));
            await ShouldLeaveNothingAsync(desktop);
        }


        // ================================================================
        // While it is open
        // ================================================================

        [Fact]
        public async Task Open_it_sees_the_screen_and_its_presses_go_through()
        {
            RawImage picture = TestPicture.Colours(64, 48);
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(picture);
            using RemoteDesktopSession session = SessionOn("KDE");

            await OpenAsync(session);

            session.Streams().Capture(new Rectangle(0, 0, 64, 48)).Pixels.ShouldBe(picture.Pixels);
            session.Presses().PressKey(30, true);
            session.Presses().WaitForAnswers();
            desktop.Service.Presses().ShouldBe(["NotifyKeyboardKeycode 30 1"]);
            _ended.ShouldBeEmpty();
        }

        // The desktop's service is not there until something calls it, as right after signing in.
        [Fact]
        public async Task A_service_that_its_first_call_starts_is_waited_for()
        {
            TestPipeWire.SkipUnlessInstalled();
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            string started = bus.Install("org.freedesktop.portal.Desktop");
            using RemoteDesktopSession session = SessionOn("KDE");

            Task opening = session.OpenAsync(_ended.Enqueue, Ct);
            SpinWait.SpinUntil(() => File.Exists(started), LONG_ENOUGH).ShouldBeTrue();
            await Task.Delay(A_MOMENT, Ct);
            opening.IsCompleted.ShouldBeFalse();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.PipeWire = pipeWire;
            desktop.Monitors.Add(monitor);

            await opening.WaitAsync(LONG_ENOUGH, Ct);
            session.Streams().Monitors().Count.ShouldBe(1);
        }

        [Fact]
        public async Task Another_is_refused_and_the_open_one_goes_on()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = SessionOn("KDE");
            await OpenAsync(session);

            (await WhyNotOpenAsync(session)).ShouldBe("A session is open already.");

            session.Streams().Monitors().Count.ShouldBe(1);
            desktop.Service.Asked().Count(x => x == "Start").ShouldBe(1);
        }

        // The first one's monitor has nothing to show yet. The second gets one of its own, as on a desktop.
        [Fact]
        public async Task Of_two_that_open_at_once_the_first_to_be_done_is_kept()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(NOTHING_YET);
            FakeMonitor slow = desktop.Monitors[0];
            using RemoteDesktopSession session = SessionOn("KDE");
            Task opening = session.OpenAsync(_ended.Enqueue, Ct);
            SpinWait.SpinUntil(slow.IsWatched, LONG_ENOUGH).ShouldBeTrue();

            using FakeMonitor quick = new FakeMonitor(desktop.PipeWire, TestPicture.Colours(100, 60));
            desktop.Service.Monitors[0] = quick;
            await OpenAsync(session);
            slow.Show(TestPicture.Colours(64, 48));

            Exception refused = await Should.ThrowAsync<InvalidOperationException>(() => opening.WaitAsync(LONG_ENOUGH, Ct));
            refused.Message.ShouldBe("A session is open already.");
            session.Streams().Monitors().ShouldHaveSingleItem().NodeId.ShouldBe(quick.NodeId);
            SpinWait.SpinUntil(() => !slow.IsWatched(), LONG_ENOUGH).ShouldBeTrue();
        }

        // By the overlay and by a recording at once, say. A new session finds them still following.
        [Fact]
        public async Task The_pointer_is_followed_until_the_last_that_follows_it_stops()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            FakeMonitor monitor = desktop.Monitors[0];
            FakeTimeProvider clock = new FakeTimeProvider();
            _environment.SetDesktop("wayland", "KDE");
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, clock);
            await OpenAsync(session, clock);
            monitor.MaxFps().ShouldBe(10);

            session.StartFollowingPointer();
            session.StartFollowingPointer();
            SpinWait.SpinUntil(() => monitor.MaxFps() == 20, LONG_ENOUGH).ShouldBeTrue();

            session.Close();
            await OpenAsync(session, clock);
            SpinWait.SpinUntil(() => monitor.MaxFps() == 20, LONG_ENOUGH).ShouldBeTrue();

            session.StopFollowingPointer();
            LetPass(clock, seconds: 3);
            SpinWait.SpinUntil(() => monitor.MaxFps() != 20, A_MOMENT).ShouldBeFalse();

            session.StopFollowingPointer();
            LetPass(clock, seconds: 3);
            SpinWait.SpinUntil(() => monitor.MaxFps() == 10, LONG_ENOUGH).ShouldBeTrue();
        }


        // ================================================================
        // The end of it
        // ================================================================

        [Fact]
        public async Task Closed_by_StepinFlow_the_desktop_is_told_and_nobody_else()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = SessionOn("KDE");
            await OpenAsync(session);
            ScreenCastStreams streams = session.Streams();
            PressQueue presses = session.Presses();

            session.Close().ShouldBeTrue();

            ShouldAllThrow(session, OFF);
            ShouldBeOver(streams, presses, OFF);
            SpinWait.SpinUntil(() => desktop.Service.Closed().Contains("the session"), LONG_ENOUGH).ShouldBeTrue();
            await ShouldLeaveNothingAsync(desktop);
            session.Close().ShouldBeFalse();
            _ended.ShouldBeEmpty();
        }

        [Fact]
        public async Task Ended_on_the_desktop_every_use_says_so_until_it_is_opened_again()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = SessionOn("KDE");
            await OpenAsync(session);
            ScreenCastStreams streams = session.Streams();
            PressQueue presses = session.Presses();

            desktop.Service.EndSession();

            ReasonItEnded(session).ShouldBe(ENDED_ON_THE_DESKTOP);
            ShouldBeOver(streams, presses, ENDED_ON_THE_DESKTOP + UNTIL_ALLOWED);
            await ShouldLeaveNothingAsync(desktop);

            await OpenAsync(session);
            session.Streams().Monitors().Count.ShouldBe(1);
            _ended.Count.ShouldBe(1);
        }

        // Its service alone, as when it crashes, or the whole bus with it.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task It_ends_with_the_desktop_it_is_from(bool isWholeBus)
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = SessionOn("KDE");
            await OpenAsync(session);

            if (isWholeBus)
                await desktop.Bus.CrashAsync();
            else
                desktop.Service.Dispose();

            ReasonItEnded(session).ShouldBe("The connection to the desktop closed.");
            SpinWait.SpinUntil(() => !desktop.Monitors[0].IsWatched(), LONG_ENOUGH).ShouldBeTrue();
        }

        // Found out by the next screenshot, which says so itself.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task And_with_the_screen_it_shows(bool isWholePipeWire)
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = SessionOn("KDE");
            await OpenAsync(session);

            if (isWholePipeWire)
                await desktop.PipeWire.CrashAsync();
            else
                desktop.Monitors[0].CutOff();

            string why = string.Empty;
            SpinWait.SpinUntil(() => HasNoScreen(session, out why), LONG_ENOUGH).ShouldBeTrue();

            string reason = ReasonItEnded(session);
            reason.ShouldStartWith("The screen's stream failed: ");
            why.ShouldBe(reason + UNTIL_ALLOWED);
            SpinWait.SpinUntil(() => desktop.Service.Closed().Contains("the session"), LONG_ENOUGH).ShouldBeTrue();
            await ShouldLeaveNoConnectionAsync(desktop.Bus);
        }

        [Fact]
        public async Task And_once_a_press_is_not_answered_in_five_seconds()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            FakeTimeProvider clock = new FakeTimeProvider();
            _environment.SetDesktop("wayland", "KDE");
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, clock);
            await OpenAsync(session, clock);
            desktop.Service.AnswersAfter = new TaskCompletionSource().Task;

            session.Presses().PressKey(30, true);
            SpinWait.SpinUntil(() => desktop.Service.Presses().Count > 0, LONG_ENOUGH).ShouldBeTrue();
            await Task.Delay(A_MOMENT, Ct);
            LetPass(clock, seconds: 5);

            ReasonItEnded(session).ShouldBe("The desktop stopped answering StepinFlow's presses.");
            await ShouldLeaveNothingAsync(desktop);
        }

        [Fact]
        public async Task Whoever_still_uses_it_as_StepinFlow_closes_is_told_that()
        {
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            RemoteDesktopSession session = SessionOn("KDE");
            await OpenAsync(session);
            ScreenCastStreams streams = session.Streams();
            PressQueue presses = session.Presses();

            session.Dispose();

            ShouldBeOver(streams, presses, "StepinFlow is closing.");
            Should.Throw<ObjectDisposedException>(() => session.Streams());
            SpinWait.SpinUntil(() => desktop.Service.Closed().Contains("the session"), LONG_ENOUGH).ShouldBeTrue();
            await ShouldLeaveNothingAsync(desktop);
            _ended.ShouldBeEmpty();
        }


        // ================================================================
        // Without one
        // ================================================================

        [Fact]
        public void Before_it_opens_every_screenshot_and_press_points_to_Home()
        {
            using RemoteDesktopSession session = SessionOn("GNOME");

            ShouldAllThrow(session, OFF);
            session.Close().ShouldBeFalse();
        }

        // The desktop does not say why it ended one, which is found out a moment later.
        [Fact]
        public async Task They_say_what_is_known_until_it_is_opened_again()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using RemoteDesktopSession session = SessionOn("KDE");

            session.SetWhyNotOpen("The screen is locked.");
            ShouldAllThrow(session, "The screen is locked.");

            await WhyNotOpenAsync(session);
            ShouldAllThrow(session, OFF);
        }

        [Fact]
        public async Task Where_it_is_unsupported_all_of_it_says_why()
        {
            _environment.SetDesktop("x11", "GNOME");
            using RemoteDesktopSession session = new RemoteDesktopSession(_token, TimeProvider.System);
            using KdeActiveLayout activeLayout = new KdeActiveLayout(null);
            KeyboardPlatform keyboard = new KeyboardPlatform(session, activeLayout, TimeProvider.System);

            session.UnsupportedReason().ShouldContain("this session is x11");
            ShouldAllThrow(session, session.UnsupportedReason());
            (await WhyNotOpenAsync(session)).ShouldBe(session.UnsupportedReason());

            // Before it reads the keyboard layouts, which on such a desktop may not be there.
            Should.Throw<InvalidOperationException>(() => keyboard.TypeText("ψ", Ct)).Message.ShouldBe(session.UnsupportedReason());
        }

        [Fact]
        public async Task Once_disposed_it_neither_opens_nor_hands_out_streams_or_presses()
        {
            RemoteDesktopSession session = SessionOn("KDE");

            session.Dispose();
            session.Dispose();

            await Should.ThrowAsync<ObjectDisposedException>(() => session.OpenAsync(_ended.Enqueue, Ct));
            Should.Throw<ObjectDisposedException>(() => session.Streams());
            Should.Throw<ObjectDisposedException>(() => session.Presses());
        }


        // ================================================================
        // Private methods
        // ================================================================

        private RemoteDesktopSession SessionOn(string desktop)
        {
            _environment.SetDesktop("wayland", desktop);
            return new RemoteDesktopSession(_token, TimeProvider.System);
        }

        private async Task<string> WhyNotOpenAsync(RemoteDesktopSession session)
        {
            Exception failure = await Should.ThrowAsync<Exception>(() => session.OpenAsync(_ended.Enqueue, Ct));
            return failure.Message;
        }

        // And off the thread that reads its connection, which a test waiting for the desktop would block.
        private async Task OpenAsync(RemoteDesktopSession session)
        {
            await session.OpenAsync(_ended.Enqueue, Ct);
            await Task.Yield();
        }

        // It looks for the first pictures by its clock, so that goes on meanwhile.
        private async Task OpenAsync(RemoteDesktopSession session, FakeTimeProvider clock)
        {
            Task opening = session.OpenAsync(_ended.Enqueue, Ct);
            for (int i = 0; i < 1000 && !opening.IsCompleted; i++)
            {
                clock.Advance(TimeSpan.FromMilliseconds(10));
                await Task.Delay(10, Ct);
            }

            await opening.WaitAsync(LONG_ENOUGH, Ct);
        }

        private static void LetPass(FakeTimeProvider clock, int seconds)
        {
            for (int i = 0; i < seconds; i++)
                clock.Advance(TimeSpan.FromSeconds(1));
        }

        private static bool HasNoScreen(RemoteDesktopSession session, out string why)
        {
            why = string.Empty;
            try
            {
                session.Streams().Capture(new Rectangle(0, 0, 10, 10));
                return false;
            }
            catch (InvalidOperationException ex)
            {
                why = ex.Message;
                return true;
            }
        }

        // Told once, and what every use says from then on.
        private string ReasonItEnded(RemoteDesktopSession session)
        {
            SpinWait.SpinUntil(() => !_ended.IsEmpty, LONG_ENOUGH).ShouldBeTrue();

            string reason = _ended.Single();
            ShouldAllThrow(session, reason + UNTIL_ALLOWED);
            session.Close().ShouldBeFalse();
            return reason;
        }

        // For who had them before it ended, as a flow in the middle of a step.
        private static void ShouldBeOver(ScreenCastStreams streams, PressQueue presses, string why)
        {
            Should.Throw<InvalidOperationException>(() => streams.Capture(new Rectangle(0, 0, 10, 10))).Message.ShouldBe(why);
            Should.Throw<InvalidOperationException>(() => presses.PressKey(30, true)).Message.ShouldBe(why);
        }

        // Nobody but the monitor itself is on PipeWire.
        private static async Task ShouldLeaveNothingAsync(AllowedDesktop desktop)
        {
            SpinWait.SpinUntil(() => !desktop.Monitors[0].IsWatched() && desktop.PipeWire.Connections() == 1, LONG_ENOUGH).ShouldBeTrue();
            await ShouldLeaveNoConnectionAsync(desktop.Bus);
        }

        // The desktop's and the one that asks are left.
        private static async Task ShouldLeaveNoConnectionAsync(TestBus bus)
        {
            using DBusConnection test = new DBusConnection(bus.Address);
            await test.ConnectAsync();

            int connections = 0;
            for (int i = 0; i < 100 && connections != 2; i++)
            {
                await Task.Delay(50, Ct);
                connections = (await test.ListServicesAsync()).Count(x => x.StartsWith(':'));
            }

            connections.ShouldBe(2);
        }

        // The session's own calls, and the adapters' that go through it.
        private static void ShouldAllThrow(RemoteDesktopSession session, string why)
        {
            MousePlatform mouse = new MousePlatform(session, TimeProvider.System);
            ScreenService screen = new ScreenService(session);
            ScreenshotService screenshots = new ScreenshotService(session);
            List<Action> uses =
            [
                () => session.Streams(),
                () => session.Presses(),
                () => mouse.CursorPosition(),
                () => mouse.MoveCursor(10, 10),
                () => mouse.ButtonDown(CursorButtonTypeEnum.LEFT_BUTTON),
                () => mouse.ScrollNotch(CursorScrollDirectionTypeEnum.DOWN),
                () => screen.GetAllMonitors(),
                () => screenshots.Capture(new Rectangle(0, 0, 10, 10)),
            ];

            foreach (Action use in uses)
                Should.Throw<InvalidOperationException>(use).Message.ShouldBe(why);
        }
    }
}
