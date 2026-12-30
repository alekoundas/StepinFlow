using Core.Paths;
using Microsoft.Extensions.Time.Testing;
using Platform.Linux.DBus;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Windowing;
using Platform.Linux.Windowing.Enums;
using Platform.Linux.Windowing.Models;
using Tmds.DBus.Protocol;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.Windowing
{
    /// <summary>The talk between StepinFlow and its script, with <see cref="FakeKWin"/> for KWin.</summary>
    public sealed class KWinScriptTests : IDisposable
    {
        private const string STUCK = "Windows cannot be found or changed: KDE's window manager does not answer.";

        private static readonly WindowRequest LIST = new WindowRequest { Type = WindowRequestTypeEnum.LIST };

        private readonly PathService _paths = new PathService(Directory.CreateTempSubdirectory("stepinflow-kwin-").FullName);

        public void Dispose()
        {
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        [Fact]
        public async Task KWin_is_given_the_script_once_and_its_file_goes()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, DesktopOf(new FakeWindow()));
            using KWinScript script = ScriptOn(bus);

            for (int i = 0; i < 3; i++)
                script.Ask(LIST).ShouldHaveSingleItem().Title.ShouldBe("Firestone");

            string file = kwin.Files().ShouldHaveSingleItem();
            Path.GetDirectoryName(file).ShouldBe(_paths.GetTempDataPath());
            (await IsTrueSoonAsync(() => !File.Exists(file))).ShouldBeTrue();
        }

        [Fact]
        public async Task Closing_has_KWin_take_the_script_out()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, DesktopOf(new FakeWindow()));
            KWinScript script = ScriptOn(bus);

            script.Ask(LIST);
            kwin.Scripts().ShouldHaveSingleItem();
            script.Dispose();
            script.Dispose();

            (await IsTrueSoonAsync(() => kwin.Scripts().Count == 0)).ShouldBeTrue();
            Should.Throw<ObjectDisposedException>(() => script.Ask(LIST));
        }

        // Each is answered with its own window, not with the one of a request beside it, and the first
        // of them have the script loaded once between them.
        [Fact]
        public async Task Requests_at_the_same_time_each_get_their_own_answer()
        {
            await using TestBus bus = await TestBus.StartAsync();
            List<FakeWindow> windows = Enumerable.Range(1, 8).Select(x => new FakeWindow { Title = $"Window {x}" }).ToList();
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, DesktopOf(windows.ToArray()));
            using KWinScript script = ScriptOn(bus);
            using Barrier together = new Barrier(windows.Count);

            // A thread each: the pool may have fewer, and these wait for one another.
            await Task.WhenAll(windows.Select(x => Task.Factory.StartNew(() =>
            {
                together.SignalAndWait(Ct);
                for (int i = 0; i < 5; i++)
                    TitleOf(script, x.Id).ShouldBe(x.Title);
            }, Ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

            kwin.Files().Count.ShouldBe(1);
        }

        [Fact]
        public async Task Without_KWin_it_says_why_and_finds_one_that_starts_later()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using KWinScript script = ScriptOn(bus);

            Should.Throw<InvalidOperationException>(() => script.Ask(LIST)).Message.ShouldStartWith("Windows cannot be found or changed: ");

            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, DesktopOf(new FakeWindow()));
            script.Ask(LIST).ShouldHaveSingleItem();
        }

        [Fact]
        public async Task A_KWin_that_takes_no_script_is_named()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, DesktopOf(new FakeWindow()));
            kwin.TakesNoScript = true;
            using KWinScript script = ScriptOn(bus);

            Should.Throw<InvalidOperationException>(() => script.Ask(LIST)).Message.ShouldBe("Windows cannot be found or changed: KDE's window manager did not take StepinFlow's script.");

            // A moment after the request has ended.
            string file = kwin.Files().ShouldHaveSingleItem();
            (await IsTrueSoonAsync(() => !File.Exists(file))).ShouldBeTrue();
        }

        [Fact]
        public async Task A_KWin_that_does_not_answer_is_given_the_script_again_by_the_next_request()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, DesktopOf(new FakeWindow()));
            kwin.IsStuck = true;
            FakeTimeProvider clock = new FakeTimeProvider();
            using KWinScript script = new KWinScript(_paths, clock, bus.Address, string.Empty);

            Task asking = Task.Run(() => script.Ask(LIST), Ct);
            while (!asking.IsCompleted)
            {
                await Task.Delay(20, Ct);
                clock.Advance(TimeSpan.FromSeconds(20));
            }

            (await Should.ThrowAsync<InvalidOperationException>(() => asking)).Message.ShouldBe(STUCK);
            (await IsTrueSoonAsync(() => kwin.Scripts().Count == 0)).ShouldBeTrue();

            kwin.IsStuck = false;
            script.Ask(LIST).ShouldHaveSingleItem();
        }

        // The request that finds out waits for as long as StepinFlow does, five seconds.
        [Fact]
        public async Task One_that_started_again_is_given_the_script_again()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, DesktopOf(new FakeWindow()));
            using KWinScript script = ScriptOn(bus);
            script.Ask(LIST).ShouldHaveSingleItem();

            await kwin.StartAgainAsync();

            Should.Throw<InvalidOperationException>(() => script.Ask(LIST)).Message.ShouldBe(STUCK);
            script.Ask(LIST).ShouldHaveSingleItem();
            kwin.Files().Count.ShouldBe(2);
        }

        // It is on the bus for as long as it has a script, where any program can call it.
        [Fact]
        public async Task A_call_the_script_never_makes_is_refused_and_disturbs_nothing()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, DesktopOf(new FakeWindow()));
            using KWinScript script = ScriptOn(bus);
            script.Ask(LIST);
            using DBusConnection stranger = new DBusConnection(bus.Address);
            await stranger.ConnectAsync();

            // const SERVICE = ":1.7"; is the script's first line.
            string stepinFlow = kwin.Texts().ShouldHaveSingleItem().Split('"')[1];
            MessageBuffer call = DBusCalls.WithoutArguments(stranger, stepinFlow, DBusKWin.CALLBACK_PATH, "org.example.Stranger", "Quit");

            (await Should.ThrowAsync<DBusErrorReplyException>(() => stranger.CallMethodAsync(call))).ErrorName.ShouldBe("org.freedesktop.DBus.Error.UnknownMethod");
            script.Ask(LIST).ShouldHaveSingleItem();
        }

        [Fact]
        public async Task What_KWin_throws_at_the_script_is_the_reason_given_and_the_script_goes_on()
        {
            await using TestBus bus = await TestBus.StartAsync();
            FakeDesktop desktop = DesktopOf(new FakeWindow { IsInFront = true });
            desktop.Error = "stackingOrder is not what it was";
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, desktop);
            using KWinScript script = ScriptOn(bus);

            Should.Throw<InvalidOperationException>(() => script.Ask(LIST)).Message.ShouldBe("Windows cannot be found or changed: Error: stackingOrder is not what it was");

            script.Ask(new WindowRequest { Type = WindowRequestTypeEnum.FRONT }).ShouldHaveSingleItem();
            kwin.Files().Count.ShouldBe(1);
        }

        // KWin gives up on the script's call after 25 seconds, here after one, and the script would
        // never hear of it.
        [Fact]
        public async Task A_script_with_nothing_to_do_is_kept_alive()
        {
            await using TestBus bus = await TestBus.StartAsync();
            FakeDesktop desktop = DesktopOf(new FakeWindow());
            desktop.TimesFaster = 25;
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, desktop);
            FakeTimeProvider clock = new FakeTimeProvider();
            using KWinScript script = new KWinScript(_paths, clock, bus.Address, string.Empty);

            script.Ask(LIST).ShouldHaveSingleItem();
            for (int i = 0; i < 10; i++)
            {
                await Task.Delay(200, Ct);
                clock.Advance(TimeSpan.FromSeconds(20));
            }

            script.Ask(LIST).ShouldHaveSingleItem();
            kwin.Files().Count.ShouldBe(1);
        }

        // As after a crash: nobody is at the address it calls.
        [Fact]
        public async Task A_script_whose_StepinFlow_is_gone_has_KWin_take_it_out()
        {
            await using TestBus bus = await TestBus.StartAsync();
            FakeDesktop desktop = DesktopOf(new FakeWindow());
            desktop.TimesFaster = 25;
            using FakeKWin kwin = await FakeKWin.StartAsync(bus.Address, desktop);

            string file = Path.GetTempFileName();
            using Stream resource = typeof(KWinScript).Assembly.GetManifestResourceStream("kwin-windows.js")!;
            using StreamReader reader = new StreamReader(resource);
            await File.WriteAllTextAsync(file, "const SERVICE = \":1.999\";\nconst SCRIPT = \"left-behind\";\n" + await reader.ReadToEndAsync(Ct), Ct);

            kwin.Execute(file, "left-behind");
            kwin.Scripts().ShouldBe(["left-behind"]);

            (await IsTrueSoonAsync(() => kwin.Scripts().Count == 0)).ShouldBeTrue();
            File.Delete(file);
        }

        [Fact]
        public void Where_the_desktop_cannot_be_driven_it_says_why()
        {
            using KWinScript script = new KWinScript(_paths, TimeProvider.System, null, "This desktop is another one.");

            Should.Throw<InvalidOperationException>(() => script.Ask(LIST)).Message.ShouldBe("This desktop is another one.");
        }

        [Fact]
        public void Without_a_session_bus_it_says_so()
        {
            using KWinScript script = new KWinScript(_paths, TimeProvider.System, null, string.Empty);

            Should.Throw<InvalidOperationException>(() => script.Ask(LIST)).Message.ShouldContain("no D-Bus session bus");
        }


        // ================================================================
        // Private methods
        // ================================================================

        private KWinScript ScriptOn(TestBus bus)
        {
            return new KWinScript(_paths, TimeProvider.System, bus.Address, string.Empty);
        }

        private static FakeDesktop DesktopOf(params FakeWindow[] windows)
        {
            return new FakeDesktop { Windows = windows.ToList() };
        }

        // KWin's ids are in braces.
        private static string TitleOf(KWinScript script, string id)
        {
            return script.Ask(new WindowRequest { Type = WindowRequestTypeEnum.FIND, WindowId = "{" + id + "}" }).ShouldHaveSingleItem().Title;
        }

        private static async Task<bool> IsTrueSoonAsync(Func<bool> condition)
        {
            for (int i = 0; i < 100 && !condition(); i++)
                await Task.Delay(50, Ct);

            return condition();
        }
    }
}
