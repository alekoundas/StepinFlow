using Platform.Linux.Input;
using Platform.Linux.SystemPermission.Window;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Tests.Windowing;

namespace Platform.Linux.Tests.Input
{
    /// <summary>
    /// GNOME's keyboard layouts switched by StepinFlow's extension, executed by Node in fake-gnome.mjs
    /// with Mutter's keyboard as each GNOME version has it.
    /// </summary>
    public sealed class GnomeLayoutSwitchTests : IDisposable
    {
        private const string OFF = "GNOME tells StepinFlow which keyboard layout is active, and switches it, only with window control. Allow it on Home. GNOME also turns window control off while the screen is locked.";
        private const string TWO_SOURCES = "[('xkb', 'us'), ('xkb', 'gr')]";

        private readonly FakeGnomeAccount _account = new FakeGnomeAccount();
        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-gsettings-").FullName;
        private int _programs;

        public void Dispose()
        {
            _account.Dispose();
            Directory.Delete(_folder, recursive: true);
        }

        // 46 to 48 lock a layout, 49 switches it with a wait, and 50 sets it as a part of the keymap.
        [Theory]
        [InlineData("46.2")]
        [InlineData("49.1")]
        [InlineData("50.1")]
        public async Task It_switches_to_a_layout_and_answers_once_Mutter_types_on_it(string gnomeVersion)
        {
            _account.GnomeVersion = gnomeVersion;
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await StartAsync(bus, new FakeDesktop { LayoutCount = 3 });
            using GnomeLayoutSwitch layouts = new GnomeLayoutSwitch(bus.Address, GSettings(TWO_SOURCES));

            layouts.ActiveLayout().ShouldBe(0);
            layouts.SwitchTo(2);

            layouts.ActiveLayout().ShouldBe(2);
        }

        [Fact]
        public async Task What_Mutter_throws_is_the_reason_given()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await StartAsync(bus, new FakeDesktop { LayoutCount = 2 });
            using GnomeLayoutSwitch layouts = new GnomeLayoutSwitch(bus.Address, GSettings(TWO_SOURCES));

            Should.Throw<InvalidOperationException>(() => layouts.SwitchTo(5)).Message.ShouldContain("Mutter has no layout 5.");
            layouts.ActiveLayout().ShouldBe(0);
        }

        [Fact]
        public async Task Without_the_extension_it_says_where_to_allow_it()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using GnomeLayoutSwitch layouts = new GnomeLayoutSwitch(bus.Address, GSettings(TWO_SOURCES));

            Should.Throw<InvalidOperationException>(() => layouts.ActiveLayout()).Message.ShouldBe(OFF);
        }

        // GNOME's keymap holds the system language's layout after the person's own, and nothing switches
        // to it. GNOME Shell has no extension here, so asking it would fail.
        [Fact]
        public async Task With_one_input_source_the_first_layout_is_active_and_GNOME_Shell_is_not_asked()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using GnomeLayoutSwitch layouts = new GnomeLayoutSwitch(bus.Address, GSettings("[('xkb', 'de')]"));

            layouts.ActiveLayout().ShouldBe(0);
        }

        // GNOME types on a default of its own then.
        [Fact]
        public async Task With_no_input_source_the_first_layout_is_active()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using GnomeLayoutSwitch layouts = new GnomeLayoutSwitch(bus.Address, GSettings("@a(ss) []"));

            layouts.ActiveLayout().ShouldBe(0);
        }

        [Fact]
        public async Task Where_gsettings_does_not_say_GNOME_Shell_is_asked()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using GnomeLayoutSwitch layouts = new GnomeLayoutSwitch(bus.Address, Program("exit 4\n"));

            Should.Throw<InvalidOperationException>(() => layouts.ActiveLayout()).Message.ShouldBe(OFF);
        }

        // GNOME loads a newer version of an extension only at the next sign-in.
        [Fact]
        public async Task An_extension_at_work_from_before_layouts_asks_for_a_sign_out()
        {
            new GnomeExtensionFiles(_account.ExtensionsFolder).Install();
            _account.TurnedOn.Add(GnomeExtensionFiles.UUID);
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using GnomeLayoutSwitch layouts = new GnomeLayoutSwitch(bus.Address, GSettings(TWO_SOURCES));

            Should.Throw<InvalidOperationException>(() => layouts.SwitchTo(1)).Message.ShouldContain("Sign out and in again.");
        }

        [Fact]
        public async Task It_is_off_while_the_screen_is_locked()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await StartAsync(bus, new FakeDesktop());
            using GnomeLayoutSwitch layouts = new GnomeLayoutSwitch(bus.Address, GSettings(TWO_SOURCES));

            await shell.LockAsync(true);

            Should.Throw<InvalidOperationException>(() => layouts.ActiveLayout()).Message.ShouldBe(OFF);
        }

        // And with no gsettings either, GNOME Shell is asked.
        [Fact]
        public void Without_a_session_bus_it_says_so()
        {
            using GnomeLayoutSwitch layouts = new GnomeLayoutSwitch(null, "no-such-gsettings");

            Should.Throw<InvalidOperationException>(() => layouts.ActiveLayout()).Message.ShouldContain("no D-Bus session bus");
        }


        // ================================================================
        // Private methods
        // ================================================================

        // With the extension in place and on.
        private Task<FakeGnomeShell> StartAsync(TestBus bus, FakeDesktop desktop)
        {
            new GnomeExtensionFiles(_account.ExtensionsFolder).Install();
            _account.TurnedOn.Add(GnomeExtensionFiles.UUID);

            return FakeGnomeShell.StartAsync(bus.Address, _account, desktop);
        }

        // Says GNOME's input sources to the question typing asks, and fails any other.
        private string GSettings(string sources)
        {
            return Program($"[ \"$*\" = 'get org.gnome.desktop.input-sources sources' ] || exit 1\necho \"{sources}\"\n");
        }

        // Executable, as a copy of sh is.
        private string Program(string script)
        {
            string path = Path.Combine(_folder, "gsettings-" + _programs++);
            File.Copy("/bin/sh", path);
            File.WriteAllText(path, "#!/bin/sh\n" + script);
            return path;
        }
    }
}
