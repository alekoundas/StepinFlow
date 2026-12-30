using Platform.Linux.SystemPermission;
using Platform.Linux.Tests.DBus;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>
    /// Why desktop control comes back by itself after a lock, and stays off once the person stopped it.
    /// </summary>
    public sealed class PersonPresenceTests
    {
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        [Theory]
        [InlineData(true, false, true)]  // Locked
        [InlineData(false, true, true)]  // Blank, which GNOME can do without locking
        [InlineData(false, false, false)] // Another account has the screen
        public async Task Away_is_locked_idle_or_not_in_front(bool isLocked, bool isIdle, bool isInFront)
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.IsLocked = isLocked;
            logind.IsIdle = isIdle;
            logind.IsInFront = isInFront;

            (await PersonOn(logind).HasLeftAsync(Ct)).ShouldBeTrue();
        }

        // GNOME ends the session first and says the screen is locked after.
        [Fact]
        public async Task A_lock_said_a_moment_later_still_counts()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();

            Task<bool> leaving = PersonOn(logind).HasLeftAsync(Ct);
            await Task.Delay(500, Ct);
            logind.IsLocked = true;

            (await leaving).ShouldBeTrue();
        }

        [Fact]
        public async Task Someone_still_at_the_screen_has_not_left()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();

            (await PersonOn(logind).HasLeftAsync(Ct)).ShouldBeFalse();
        }

        // Unlocked while another account is still in front, as after a switch on KDE, is not back yet.
        [Fact]
        public async Task The_return_is_once_nothing_keeps_them_away()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.IsLocked = true;
            logind.IsInFront = false;

            Task returning = PersonOn(logind).WaitForReturnAsync(Ct);
            logind.IsLocked = false;
            await Task.Delay(1500, Ct);
            returning.IsCompleted.ShouldBeFalse();

            logind.IsInFront = true;
            await returning.WaitAsync(LONG_ENOUGH, Ct);
        }

        [Fact]
        public async Task Stopping_ends_the_wait()
        {
            await using FakeLogind logind = await FakeLogind.StartAsync();
            logind.IsLocked = true;
            using CancellationTokenSource stop = new CancellationTokenSource();

            Task returning = PersonOn(logind).WaitForReturnAsync(stop.Token);
            await stop.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(() => returning.WaitAsync(LONG_ENOUGH, Ct));
        }

        [Fact]
        public async Task Without_a_system_bus_it_says_so()
        {
            PersonPresence person = new PersonPresence(TimeProvider.System, null);

            (await Should.ThrowAsync<InvalidOperationException>(() => person.HasLeftAsync(Ct))).Message.ShouldBe("This system has no D-Bus system bus, which logind is on.");
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static PersonPresence PersonOn(FakeLogind logind)
        {
            return new PersonPresence(TimeProvider.System, logind.BusAddress);
        }
    }
}
