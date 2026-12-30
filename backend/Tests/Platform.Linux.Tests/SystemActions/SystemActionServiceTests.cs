using Platform.Linux.SystemActions;
using Platform.Linux.Tests.DBus;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.SystemActions
{
    // Never against the real logind, which would lock this PC, put it to sleep or shut it down.
    public sealed class SystemActionServiceTests
    {
        private static readonly DateTimeOffset NOW = new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        // An app started from the desktop's menu is in no session itself, so "auto" and not "self".
        [Fact]
        public async Task Locking_locks_the_session_of_whoever_is_at_the_PC()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();

            (await ServiceOn(logind.BusAddress).LockAsync(Ct)).ShouldBeNull();

            logind.Asked.ShouldBe(["/org/freedesktop/login1/session/auto Lock"]);
        }

        [Fact]
        public async Task Sleeping_is_done_once_the_PC_is_awake_again()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();

            Task<string?> sleeping = ServiceOn(logind.BusAddress).SleepAsync(Ct);
            await logind.Asleep.WaitAsync(LONG_ENOUGH, Ct);
            await Task.Delay(200, Ct);
            sleeping.IsCompleted.ShouldBeFalse();

            logind.WakeUp();
            (await sleeping.WaitAsync(LONG_ENOUGH, Ct)).ShouldBeNull();
        }

        [Fact]
        public async Task Stopping_ends_the_wait_for_the_PC_to_wake()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            using CancellationTokenSource stop = new CancellationTokenSource();

            Task<string?> sleeping = ServiceOn(logind.BusAddress).SleepAsync(stop.Token);
            await logind.Asleep.WaitAsync(LONG_ENOUGH, Ct);
            await stop.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(() => sleeping.WaitAsync(LONG_ENOUGH, Ct));
        }

        // logind alone, as when it crashes, or the whole bus with it. Nothing would tell of the waking.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task So_does_logind_going_meanwhile_and_it_is_told(bool isWholeBus)
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();

            Task<string?> sleeping = ServiceOn(logind.BusAddress).SleepAsync(Ct);
            await logind.Asleep.WaitAsync(LONG_ENOUGH, Ct);
            if (isWholeBus)
                await logind.CrashBusAsync();
            else
                logind.End();

            (await sleeping.WaitAsync(LONG_ENOUGH, Ct)).ShouldBe("The connection to logind closed.");
        }

        [Fact]
        public async Task A_shutdown_is_scheduled_for_when_its_delay_is_over()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();

            (await ServiceOn(logind.BusAddress).ScheduleShutdownAsync(TimeSpan.FromSeconds(90), Ct)).ShouldBeNull();

            logind.Scheduled.ShouldBe("poweroff");
            logind.ScheduledAt.ShouldBe((ulong)NOW.AddSeconds(90).ToUnixTimeMilliseconds() * 1000);
        }

        // As a flow that sleeps and then shuts down: logind leaves the sleep where a schedule goes.
        [Fact]
        public async Task A_shutdown_can_follow_a_sleep()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            SystemActionService service = ServiceOn(logind.BusAddress);

            Task<string?> sleeping = service.SleepAsync(Ct);
            await logind.Asleep.WaitAsync(LONG_ENOUGH, Ct);
            logind.WakeUp();
            await sleeping.WaitAsync(LONG_ENOUGH, Ct);

            (await service.ScheduleShutdownAsync(TimeSpan.FromMinutes(1), Ct)).ShouldBeNull();

            logind.Scheduled.ShouldBe("poweroff");
        }

        // logind itself would replace the first without a word.
        [Theory]
        [InlineData("poweroff")]
        [InlineData("reboot")]
        public async Task A_second_shutdown_is_refused_and_the_first_stays(string scheduled)
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.Scheduled = scheduled;
            logind.ScheduledAt = 42;

            (await ServiceOn(logind.BusAddress).ScheduleShutdownAsync(TimeSpan.Zero, Ct)).ShouldBe("A shutdown or a restart is already scheduled.");

            (logind.Scheduled, logind.ScheduledAt).ShouldBe((scheduled, 42ul));
        }

        [Theory]
        [InlineData("poweroff")]
        [InlineData("")]
        public async Task Cancelling_leaves_none_scheduled_whether_or_not_one_was(string scheduled)
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.Scheduled = scheduled;

            (await ServiceOn(logind.BusAddress).CancelShutdownAsync(Ct)).ShouldBeNull();

            logind.Scheduled.ShouldBeEmpty();
        }

        // GNOME and NetworkManager always hold the first two, which stop nothing: one only delays, the
        // other is about the lid.
        [Theory]
        [InlineData("org.freedesktop.login1.BlockedByInhibitorLock")]
        [InlineData("org.freedesktop.DBus.Error.InteractiveAuthorizationRequired")] // Before systemd 257
        public async Task A_program_that_blocks_it_is_named_with_its_reason(string error)
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.BlockedError = error;
            logind.Inhibit("sleep", "NetworkManager", "NetworkManager needs to turn off networks", "delay");
            logind.Inhibit("handle-lid-switch", "gsd-power", "External monitor attached", "block");
            logind.Inhibit("sleep:shutdown:idle", "PackageKit", "Installing updates", "block");

            SystemActionService service = ServiceOn(logind.BusAddress);
            (await service.SleepAsync(Ct)).ShouldBe("This PC is kept from sleeping by PackageKit (Installing updates).");
            (await service.ScheduleShutdownAsync(TimeSpan.Zero, Ct)).ShouldBe("This PC is kept from shutting down by PackageKit (Installing updates).");
        }

        // GNOME asks logind in its own name, and the person's own name is all logind could say.
        [Fact]
        public async Task On_GNOME_it_is_the_programs_that_asked_its_session_manager()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            using FakeGnomeSession gnome = await FakeGnomeSession.StartAsync(logind.BusAddress);
            logind.Inhibit("shutdown", "person", "user session inhibited", "block");
            logind.Inhibit("sleep", "person", "user session inhibited", "block");
            gnome.Inhibit("org.gnome.Ptyxis", "A foreground process is running", 1);
            gnome.Inhibit("firefox", "video-playing", 4 + 8);
            gnome.Inhibit("org.gnome.TextEditor", string.Empty, 1);

            SystemActionService service = ServiceOn(logind.BusAddress);
            (await service.ScheduleShutdownAsync(TimeSpan.Zero, Ct))
                .ShouldBe("This PC is kept from shutting down by org.gnome.Ptyxis (A foreground process is running), org.gnome.TextEditor.");
            (await service.SleepAsync(Ct)).ShouldBe("This PC is kept from sleeping by firefox (video-playing).");
        }

        [Fact]
        public async Task A_block_nobody_owns_up_to_is_answered_in_logind_s_own_words()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.Inhibit("shutdown", "person", "user session inhibited", "block");

            (await ServiceOn(logind.BusAddress).ScheduleShutdownAsync(TimeSpan.Zero, Ct)).ShouldBe("Operation denied due to active block inhibitor");
        }

        // Its program let go between the two questions.
        [Fact]
        public async Task So_is_one_that_has_ended_since()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.WhyNotError = "org.freedesktop.login1.BlockedByInhibitorLock";
            logind.WhyNot = "Operation denied due to active block inhibitor";

            (await ServiceOn(logind.BusAddress).SleepAsync(Ct)).ShouldBe("Operation denied due to active block inhibitor");
        }

        [Fact]
        public async Task A_refusal_for_another_reason_blames_no_program()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.Inhibit("sleep", "PackageKit", "Installing updates", "block");
            logind.WhyNotError = "org.freedesktop.login1.SleepVerbNotSupported";
            logind.WhyNot = "Sleep verb 'suspend' is not supported";

            (await ServiceOn(logind.BusAddress).SleepAsync(Ct)).ShouldBe("Sleep verb 'suspend' is not supported");
        }

        [Fact]
        public async Task What_logind_refuses_is_answered_with_its_reason()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.WhyNot = "Interactive authentication required.";

            foreach (string? answer in await EachAsync(ServiceOn(logind.BusAddress)))
                answer.ShouldBe("Interactive authentication required.");
        }

        [Fact]
        public async Task Without_a_system_bus_each_action_says_why_not()
        {
            foreach (string? answer in await EachAsync(ServiceOn(null)))
                answer.ShouldBe("This system has no D-Bus system bus, which locking, sleeping and shutting down go through.");

            foreach (string? answer in await EachAsync(ServiceOn("unix:path=/run/no-such-bus")))
                answer.ShouldNotBeNullOrWhiteSpace();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static SystemActionService ServiceOn(string? busAddress)
        {
            return new SystemActionService(new StoppedClock(), busAddress, busAddress);
        }

        private static async Task<List<string?>> EachAsync(SystemActionService service)
        {
            return
            [
                await service.LockAsync(Ct),
                await service.SleepAsync(Ct),
                await service.ScheduleShutdownAsync(TimeSpan.FromMinutes(1), Ct),
                await service.CancelShutdownAsync(Ct),
            ];
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class StoppedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow()
            {
                return NOW;
            }
        }
    }
}
