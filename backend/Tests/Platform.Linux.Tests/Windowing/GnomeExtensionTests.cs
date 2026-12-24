using Platform.Linux.SystemPermission;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Windowing;
using Platform.Linux.Windowing.Enums;
using Platform.Linux.Windowing.Models;

namespace Platform.Linux.Tests.Windowing
{
    /// <summary>The talk between StepinFlow and its extension, with <see cref="FakeGnomeShell"/> for GNOME Shell.</summary>
    public sealed class GnomeExtensionTests : IDisposable
    {
        private const string OFF = "Windows cannot be found or changed: window control is off. Allow it on Home. GNOME also turns it off while the screen is locked.";
        private const string STUCK = "Windows cannot be found or changed: GNOME Shell does not answer.";

        private static readonly WindowRequest LIST = new WindowRequest { Type = WindowRequestTypeEnum.LIST };

        private readonly FakeGnomeAccount _account = new FakeGnomeAccount();

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        public void Dispose()
        {
            _account.Dispose();
        }

        [Fact]
        public async Task Without_the_extension_it_says_where_to_allow_it()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using GnomeExtension extension = new GnomeExtension(bus.Address, string.Empty);

            Should.Throw<InvalidOperationException>(() => extension.Ask(LIST)).Message.ShouldBe(OFF);
        }

        [Fact]
        public async Task It_is_off_while_the_screen_is_locked_and_on_again_after()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await StartAsync(bus, new FakeWindow());
            using GnomeExtension extension = new GnomeExtension(bus.Address, string.Empty);

            extension.Ask(LIST).ShouldHaveSingleItem().Title.ShouldBe("Firestone");

            await shell.LockAsync(isLocked: true);
            Should.Throw<InvalidOperationException>(() => extension.Ask(LIST)).Message.ShouldBe(OFF);

            await shell.LockAsync(isLocked: false);
            extension.Ask(LIST).ShouldHaveSingleItem();
        }

        // Each is answered with its own window, not with the one of a request beside it.
        [Fact]
        public async Task Requests_at_the_same_time_each_get_their_own_answer()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await StartAsync(bus, Enumerable.Range(1, 8).Select(x => new FakeWindow { Title = $"Window {x}" }).ToArray());
            using GnomeExtension extension = new GnomeExtension(bus.Address, string.Empty);
            using Barrier together = new Barrier(8);

            // A thread each: the pool may have fewer, and these wait for one another.
            await Task.WhenAll(extension.Ask(LIST).Select(window => Task.Factory.StartNew(() =>
            {
                together.SignalAndWait(Ct);
                for (int i = 0; i < 5; i++)
                    extension.Ask(new WindowRequest { Type = WindowRequestTypeEnum.FIND, WindowId = window.Id }).ShouldHaveSingleItem().Title.ShouldBe(window.Title);
            }, Ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)));
        }

        // As when GNOME Shell crashes: the next one has the extension on again by itself.
        [Fact]
        public async Task Without_GNOME_Shell_it_says_why_and_finds_one_that_starts_later()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using GnomeExtension extension = new GnomeExtension(bus.Address, string.Empty);

            string whyNot = Should.Throw<InvalidOperationException>(() => extension.Ask(LIST)).Message;
            whyNot.ShouldStartWith("Windows cannot be found or changed: ");
            whyNot.ShouldContain("org.gnome.Shell");

            using FakeGnomeShell shell = await StartAsync(bus, new FakeWindow());
            extension.Ask(LIST).ShouldHaveSingleItem();
        }

        // Waits for as long as StepinFlow does, five seconds.
        [Fact]
        public async Task A_GNOME_Shell_that_does_not_answer_is_named()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            shell.AnswersAfter = new TaskCompletionSource().Task;
            using GnomeExtension extension = new GnomeExtension(bus.Address, string.Empty);

            Should.Throw<InvalidOperationException>(() => extension.Ask(LIST)).Message.ShouldBe(STUCK);
        }

        [Fact]
        public async Task What_GNOME_throws_at_the_extension_is_the_reason_given_and_the_extension_goes_on()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await StartAsync(bus, new FakeDesktop { Windows = [new FakeWindow { IsInFront = true }], Error = "list_all_windows is not what it was" });
            using GnomeExtension extension = new GnomeExtension(bus.Address, string.Empty);

            Should.Throw<InvalidOperationException>(() => extension.Ask(LIST)).Message.ShouldBe("Windows cannot be found or changed: Error: list_all_windows is not what it was");

            extension.Ask(new WindowRequest { Type = WindowRequestTypeEnum.FRONT }).ShouldHaveSingleItem();
        }

        // A newer StepinFlow meets the older extension until the next sign-in.
        [Fact]
        public async Task A_request_the_extension_does_not_know_is_refused()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await StartAsync(bus, new FakeWindow());
            using GnomeExtension extension = new GnomeExtension(bus.Address, string.Empty);

            WindowRequest unknown = new WindowRequest { Type = (WindowRequestTypeEnum)99, WindowId = extension.Ask(LIST).ShouldHaveSingleItem().Id };

            Should.Throw<InvalidOperationException>(() => extension.Ask(unknown)).Message.ShouldBe("Windows cannot be found or changed: Error: There is no request named 99.");
        }

        [Fact]
        public void Where_the_desktop_cannot_be_driven_it_says_why()
        {
            using GnomeExtension extension = new GnomeExtension(null, "This desktop is another one.");

            Should.Throw<InvalidOperationException>(() => extension.Ask(LIST)).Message.ShouldBe("This desktop is another one.");
        }

        [Fact]
        public void Without_a_session_bus_it_says_so()
        {
            using GnomeExtension extension = new GnomeExtension(null, string.Empty);

            Should.Throw<InvalidOperationException>(() => extension.Ask(LIST)).Message.ShouldContain("no D-Bus session bus");
        }


        // ================================================================
        // Private methods
        // ================================================================

        private Task<FakeGnomeShell> StartAsync(TestBus bus, params FakeWindow[] windows)
        {
            return StartAsync(bus, new FakeDesktop { Windows = windows.ToList() });
        }

        // With the extension in place and on.
        private Task<FakeGnomeShell> StartAsync(TestBus bus, FakeDesktop desktop)
        {
            new GnomeExtensionFiles(_account.ExtensionsFolder).Install();
            _account.TurnedOn.Add(GnomeExtensionFiles.UUID);

            return FakeGnomeShell.StartAsync(bus.Address, _account, desktop);
        }
    }
}
