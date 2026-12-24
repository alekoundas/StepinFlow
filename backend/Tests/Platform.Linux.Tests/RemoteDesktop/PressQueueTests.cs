using Microsoft.Extensions.Time.Testing;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Tests.DBus;
using System.Drawing;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.RemoteDesktop
{
    /// <summary>A session's presses, with <see cref="FakeRemoteDesktop"/> for the desktop.</summary>
    public sealed class PressQueueTests : IDisposable
    {
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        private readonly TaskCompletionSource<string> _failed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        private DBusConnection? _connection;

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        [Fact]
        public async Task The_presses_reach_the_desktop_in_the_order_made()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            PressQueue presses = await StartAsync(bus, TimeProvider.System);

            presses.MovePointer(new SharedMonitor { NodeId = 41 }, new PointF(10, 20));
            presses.PressButton(0x110, true);
            presses.PressButton(0x110, false);
            presses.Scroll(true, -1);
            presses.Scroll(false, 1);
            presses.PressKey(30, true);
            presses.PressKeysym(0x61, false);
            presses.WaitForAnswers();

            desktop.Presses().ShouldBe(
            [
                "NotifyPointerMotionAbsolute 41 10 20",
                "NotifyPointerButton 272 1",
                "NotifyPointerButton 272 0",
                "NotifyPointerAxisDiscrete 1 -1",
                "NotifyPointerAxisDiscrete 0 1",
                "NotifyKeyboardKeycode 30 1",
                "NotifyKeyboardKeysym 97 0",
            ]);
        }

        // Sent before it, a press could overtake the one ahead.
        [Fact]
        public async Task A_press_waits_for_the_answer_to_the_one_ahead()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            TaskCompletionSource answer = new TaskCompletionSource();
            desktop.AnswersAfter = answer.Task;
            PressQueue presses = await StartAsync(bus, TimeProvider.System);

            presses.PressKey(30, true);
            presses.PressKey(30, false);
            SpinWait.SpinUntil(() => desktop.Presses().Count > 0, LONG_ENOUGH).ShouldBeTrue();
            await Task.Delay(300, Ct);
            desktop.Presses().ShouldBe(["NotifyKeyboardKeycode 30 1"]);

            answer.SetResult();
            presses.WaitForAnswers();
            desktop.Presses().ShouldBe(["NotifyKeyboardKeycode 30 1", "NotifyKeyboardKeycode 30 0"]);
        }

        [Fact]
        public async Task A_refused_press_does_not_end_the_session()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.IsRefusing = true;
            PressQueue presses = await StartAsync(bus, TimeProvider.System);

            presses.PressKey(30, true);
            presses.PressKey(30, false);
            presses.WaitForAnswers();

            desktop.Presses().Count.ShouldBe(2);
            _failed.Task.IsCompleted.ShouldBeFalse();
        }

        [Fact]
        public async Task A_desktop_that_does_not_answer_in_five_seconds_is_stuck()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.AnswersAfter = new TaskCompletionSource().Task;
            FakeTimeProvider clock = new FakeTimeProvider();
            PressQueue presses = await StartAsync(bus, clock);

            presses.PressKey(30, true);
            SpinWait.SpinUntil(() => desktop.Presses().Count > 0, LONG_ENOUGH).ShouldBeTrue();
            await Task.Delay(300, Ct);
            clock.Advance(TimeSpan.FromMilliseconds(4_999));
            _failed.Task.IsCompleted.ShouldBeFalse();
            clock.Advance(TimeSpan.FromMilliseconds(1));

            (await _failed.Task.WaitAsync(LONG_ENOUGH, Ct)).ShouldBe("The desktop stopped answering StepinFlow's presses.");
        }

        [Fact]
        public async Task A_connection_that_closes_is_named()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.AnswersAfter = new TaskCompletionSource().Task;
            PressQueue presses = await StartAsync(bus, TimeProvider.System);

            presses.PressKey(30, true);
            _connection?.Dispose();

            (await _failed.Task.WaitAsync(LONG_ENOUGH, Ct)).ShouldBe("The connection to the desktop closed.");
        }

        // Nothing sends its presses, so the wait has only the closing to end it.
        [Fact]
        public async Task Once_closed_it_takes_no_press_and_ends_a_wait()
        {
            using DBusConnection neverOpened = new DBusConnection("unix:path=/nowhere");
            PressQueue presses = new PressQueue(neverOpened, FakeRemoteDesktop.SESSION, TimeProvider.System);
            Task waiting = Task.Run(presses.WaitForAnswers, Ct);
            await Task.Delay(300, Ct);
            waiting.IsCompleted.ShouldBeFalse();

            presses.Close("Someone stopped it.");

            (await Should.ThrowAsync<InvalidOperationException>(() => waiting.WaitAsync(LONG_ENOUGH, Ct))).Message.ShouldBe("Someone stopped it.");
            Should.Throw<InvalidOperationException>(() => presses.PressKey(30, true)).Message.ShouldBe("Someone stopped it.");
        }

        public void Dispose()
        {
            _connection?.Dispose();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<PressQueue> StartAsync(TestBus bus, TimeProvider timeProvider)
        {
            _connection = new DBusConnection(bus.Address);
            await _connection.ConnectAsync();
            PressQueue presses = new PressQueue(_connection, FakeRemoteDesktop.SESSION, timeProvider);
            _ = presses.SendAsync((string reason) =>
            {
                // As the session does.
                presses.Close(reason);
                _failed.SetResult(reason);
            });

            // Off the thread that reads the connection, which a wait for the answers would block.
            await Task.Yield();
            return presses;
        }
    }
}
