using Core.Enums;
using Core.Models.Dtos;
using Platform.Linux.SystemPermission;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Tests.Windowing;
using Platform.Linux.Windowing;
using Platform.Linux.Windowing.Enums;
using Platform.Linux.Windowing.Models;

namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>
    /// Window control on GNOME, from the first request to its end, with <see cref="FakeGnomeShell"/> for
    /// GNOME Shell. Starting another one on the same account is signing out and in.
    /// </summary>
    public sealed class WindowPermissionTests : IDisposable
    {
        private readonly FakeGnomeAccount _account = new FakeGnomeAccount();
        private readonly GnomeExtensionFiles _files;

        public WindowPermissionTests()
        {
            _files = new GnomeExtensionFiles(_account.ExtensionsFolder);
        }

        private string Folder
        {
            get { return Path.Combine(_account.ExtensionsFolder, GnomeExtensionFiles.UUID); }
        }

        public void Dispose()
        {
            _account.Dispose();
        }


        // ================================================================
        // Requesting
        // ================================================================

        [Fact]
        public async Task The_first_request_takes_a_sign_out_and_the_next_launch_turns_it_on()
        {
            await using TestBus bus = await TestBus.StartAsync();

            using (FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account))
            {
                using WindowPermission permission = PermissionOn(bus);
                permission.StartAtLaunch();
                permission.Request().ShouldBeTrue();

                (await SettledAsync(permission, PermissionStateEnum.SIGN_OUT_NEEDED)).Message.ShouldContain("sign out and in again");
                permission.Request().ShouldBeFalse();

                // StepinFlow started again changes nothing yet.
                using WindowPermission tooEarly = PermissionOn(bus);
                tooEarly.StartAtLaunch();
                await SettledAsync(tooEarly, PermissionStateEnum.SIGN_OUT_NEEDED);
            }

            using FakeGnomeShell signedIn = await FakeGnomeShell.StartAsync(bus.Address, _account, new FakeDesktop { Windows = [new FakeWindow()] });
            using WindowPermission atLaunch = PermissionOn(bus);
            atLaunch.StartAtLaunch();
            (await SettledAsync(atLaunch, PermissionStateEnum.GRANTED)).Message.ShouldBeEmpty();

            using GnomeExtension extension = new GnomeExtension(bus.Address, string.Empty);
            extension.Ask(new WindowRequest { Type = WindowRequestTypeEnum.LIST }).ShouldHaveSingleItem().Title.ShouldBe("Firestone");
        }

        // GNOME Shell says that one is turned on before it loads it.
        [Fact]
        public async Task It_is_granted_once_GNOME_has_loaded_it()
        {
            await using TestBus bus = await TestBus.StartAsync();
            _files.Install();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            shell.LoadsAfter = Task.Delay(1_000, TestContext.Current.CancellationToken);
            using WindowPermission permission = PermissionOn(bus);

            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.GRANTED);

            shell.LoadsAfter.IsCompleted.ShouldBeTrue();
        }

        [Fact]
        public async Task Each_change_is_said_the_wait_included()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);

            List<PermissionStateEnum> said = new List<PermissionStateEnum>();
            WindowPermission? permission = null;
            permission = new WindowPermission(bus.Address, string.Empty, _files, TimeProvider.System, () => said.Add(permission!.GetStatus().State));

            permission.Request();
            await SettledAsync(permission, PermissionStateEnum.SIGN_OUT_NEEDED);
            permission.Stop();
            await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED);
            permission.Dispose();

            said.ShouldBe([PermissionStateEnum.WAITING, PermissionStateEnum.SIGN_OUT_NEEDED, PermissionStateEnum.WAITING, PermissionStateEnum.NOT_GRANTED]);
        }

        // GNOME Shell is slow to answer just after a sign-in.
        [Fact]
        public async Task A_request_waits_though_the_launch_is_still_looking()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            TaskCompletionSource answers = new TaskCompletionSource();
            shell.AnswersAfter = answers.Task;

            List<PermissionStateEnum> said = new List<PermissionStateEnum>();
            WindowPermission? permission = null;
            permission = new WindowPermission(bus.Address, string.Empty, _files, TimeProvider.System, () => said.Add(permission!.GetStatus().State));

            permission.StartAtLaunch();
            permission.Request().ShouldBeTrue();
            answers.SetResult();
            await SettledAsync(permission, PermissionStateEnum.SIGN_OUT_NEEDED);
            permission.Dispose();

            said.ShouldBe([PermissionStateEnum.WAITING, PermissionStateEnum.SIGN_OUT_NEEDED]);
        }

        [Fact]
        public async Task An_extension_that_cannot_be_written_says_why()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using WindowPermission permission = PermissionOn(bus);
            await File.WriteAllTextAsync(Folder, "a file where its folder goes", TestContext.Current.CancellationToken);

            permission.Request();

            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldContain(Folder);
        }


        // ================================================================
        // Stopping
        // ================================================================

        [Fact]
        public async Task A_stop_removes_it_at_once_and_it_takes_a_sign_out_again()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await SignInWithItAsync(bus);
            using WindowPermission permission = await GrantedAsync(bus);

            permission.Stop().ShouldBeTrue();

            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldBeEmpty();
            Directory.Exists(Folder).ShouldBeFalse();
            permission.Stop().ShouldBeFalse();

            permission.Request();
            await SettledAsync(permission, PermissionStateEnum.SIGN_OUT_NEEDED);
        }

        [Fact]
        public async Task A_stop_before_the_sign_out_takes_it_back()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using WindowPermission permission = PermissionOn(bus);

            permission.Request();
            await SettledAsync(permission, PermissionStateEnum.SIGN_OUT_NEEDED);
            permission.Stop().ShouldBeTrue();

            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldBeEmpty();
            Directory.Exists(Folder).ShouldBeFalse();
        }


        // ================================================================
        // What the person does in GNOME
        // ================================================================

        [Fact]
        public async Task One_turned_off_in_GNOME_stays_off_until_it_is_requested()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await SignInWithItAsync(bus);
            using WindowPermission permission = await GrantedAsync(bus);

            await shell.TurnAsync(GnomeExtensionFiles.UUID, isOn: false);
            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldBe("The extension is turned off in GNOME. Request turns it on.");

            using WindowPermission atLaunch = PermissionOn(bus);
            atLaunch.StartAtLaunch();
            (await SettledAsync(atLaunch, PermissionStateEnum.NOT_GRANTED)).Message.ShouldBe("The extension is turned off in GNOME. Request turns it on.");
            _account.TurnedOn.ShouldBeEmpty();

            atLaunch.Request();
            await SettledAsync(atLaunch, PermissionStateEnum.GRANTED);
            await SettledAsync(permission, PermissionStateEnum.GRANTED);
        }

        // The switch is for the person's other extensions too, so it is theirs to turn.
        [Fact]
        public async Task With_every_extension_off_it_says_so_and_turns_none_on()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await SignInWithItAsync(bus);
            using WindowPermission permission = await GrantedAsync(bus);

            await shell.TurnAllAsync(isOn: false);
            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldContain("every extension turned off");

            permission.Request();
            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldContain("every extension turned off");
            _account.AreExtensionsOn.ShouldBeFalse();

            await shell.TurnAllAsync(isOn: true);
            await SettledAsync(permission, PermissionStateEnum.GRANTED);
        }

        // GNOME Shell says that the extension changed, and it stays turned on.
        [Fact]
        public async Task A_locked_screen_changes_nothing()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await SignInWithItAsync(bus);
            int timesSaid = 0;
            using WindowPermission permission = new WindowPermission(bus.Address, string.Empty, _files, TimeProvider.System, () => timesSaid++);
            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.GRANTED);

            await shell.LockAsync(isLocked: true);

            await Task.Delay(400, TestContext.Current.CancellationToken);
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.GRANTED);
            timesSaid.ShouldBe(1);
        }


        // ================================================================
        // Newer versions
        // ================================================================

        [Fact]
        public async Task A_launch_puts_a_newer_one_in_place_for_the_next_sign_in()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await SignInWithItAsync(bus);
            string script = Path.Combine(Folder, "extension.js");
            string shipped = await File.ReadAllTextAsync(script, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(script, "// An older one", TestContext.Current.CancellationToken);

            using WindowPermission permission = PermissionOn(bus);
            permission.StartAtLaunch();

            (await SettledAsync(permission, PermissionStateEnum.GRANTED)).Message.ShouldContain("newer version of the extension");
            (await File.ReadAllTextAsync(script, TestContext.Current.CancellationToken)).ShouldBe(shipped);
        }

        // Its metadata.json has to name each GNOME.
        [Fact]
        public async Task After_a_GNOME_the_installed_one_does_not_name_a_launch_needs_one_more_sign_out()
        {
            await using TestBus bus = await TestBus.StartAsync();
            _files.Install();
            _account.TurnedOn.Add(GnomeExtensionFiles.UUID);
            await File.WriteAllTextAsync(Path.Combine(Folder, "metadata.json"), $$"""{ "uuid": "{{GnomeExtensionFiles.UUID}}", "shell-version": ["46"] }""", TestContext.Current.CancellationToken);

            using (FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account))
            using (WindowPermission permission = PermissionOn(bus))
            {
                permission.StartAtLaunch();
                (await SettledAsync(permission, PermissionStateEnum.SIGN_OUT_NEEDED)).Message.ShouldContain("newer version of the extension");
            }

            using FakeGnomeShell signedIn = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using WindowPermission atLaunch = await GrantedAsync(bus);
        }

        [Fact]
        public async Task A_GNOME_StepinFlow_does_not_know_yet_is_named()
        {
            await using TestBus bus = await TestBus.StartAsync();
            _account.GnomeVersion = "99.1";
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            using WindowPermission permission = PermissionOn(bus);

            permission.StartAtLaunch();

            (await SettledAsync(permission, PermissionStateEnum.UNSUPPORTED)).Message.ShouldContain("does not know GNOME 99.1");
            permission.Request().ShouldBeFalse();
        }


        // ================================================================
        // When GNOME does not go along
        // ================================================================

        [Fact]
        public async Task What_it_throws_as_GNOME_loads_it_is_said()
        {
            await using TestBus bus = await TestBus.StartAsync();
            _files.Install();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, _account);
            shell.LoadError = "Meta.WindowType is not what it was";
            using WindowPermission permission = PermissionOn(bus);

            permission.StartAtLaunch();

            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldContain("Meta.WindowType is not what it was");
        }

        [Fact]
        public async Task Without_GNOME_Shell_it_says_so()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using WindowPermission permission = PermissionOn(bus);

            permission.StartAtLaunch();

            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldStartWith("GNOME Shell could not be asked: ");
        }

        [Theory]
        [InlineData("This session is another one.", "This session is another one.")]
        [InlineData("", "This session has no D-Bus session bus, which GNOME Shell is asked over.")]
        public void Where_it_is_unsupported_nothing_is_asked(string unsupportedReason, string message)
        {
            bool isSaid = false;
            using WindowPermission permission = new WindowPermission(null, unsupportedReason, _files, TimeProvider.System, () => isSaid = true);

            permission.StartAtLaunch();
            permission.Request().ShouldBeFalse();
            permission.Stop().ShouldBeFalse();

            permission.GetStatus().State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            permission.GetStatus().Message.ShouldBe(message);
            isSaid.ShouldBeFalse();
        }

        // As in Ubuntu 24.04's X11 session, which has a GNOME Shell too.
        [Fact]
        public async Task Where_it_is_unsupported_a_launch_leaves_GNOME_Shell_alone()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeGnomeShell shell = await SignInWithItAsync(bus);
            using WindowPermission permission = new WindowPermission(bus.Address, "This session is another one.", _files, TimeProvider.System, () => { });

            permission.StartAtLaunch();

            await Task.Delay(400, TestContext.Current.CancellationToken);
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private WindowPermission PermissionOn(TestBus bus)
        {
            return new WindowPermission(bus.Address, string.Empty, _files, TimeProvider.System, () => { });
        }

        // After it was turned on once.
        private async Task<FakeGnomeShell> SignInWithItAsync(TestBus bus)
        {
            _files.Install();
            _files.SayTurnedOn();
            _account.TurnedOn.Add(GnomeExtensionFiles.UUID);

            return await FakeGnomeShell.StartAsync(bus.Address, _account);
        }

        private async Task<WindowPermission> GrantedAsync(TestBus bus)
        {
            WindowPermission permission = PermissionOn(bus);
            permission.StartAtLaunch();
            (await SettledAsync(permission, PermissionStateEnum.GRANTED)).Message.ShouldBeEmpty();

            return permission;
        }

        // Its status once it is in this state. Not granted is where it begins too, so that one is waited
        // for until nothing is under way.
        private static async Task<PermissionStatusDto> SettledAsync(WindowPermission permission, PermissionStateEnum state)
        {
            if (state == PermissionStateEnum.NOT_GRANTED)
                await Task.Delay(400, TestContext.Current.CancellationToken);

            for (int i = 0; i < 100 && permission.GetStatus().State != state; i++)
                await Task.Delay(50, TestContext.Current.CancellationToken);

            PermissionStatusDto status = permission.GetStatus();
            status.State.ShouldBe(state, status.Message);
            return status;
        }
    }
}
