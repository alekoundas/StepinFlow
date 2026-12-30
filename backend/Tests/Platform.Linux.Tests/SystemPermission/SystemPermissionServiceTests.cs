using Core.Enums;
using Core.Models.Dtos;
using Core.Paths;
using Core.Ports;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.SystemPermission;
using Platform.Linux.Tests.Browser;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Tests.RemoteDesktop;
using Platform.Linux.Tests.Windowing;
using Tests.Shared.Fakes;
using Tests.Shared.Ports;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>
    /// Home's card on each desktop: its rows, what launch asks for, and that each button reaches its own
    /// row, with the desktop's stand-ins on the bus of the session.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class SystemPermissionServiceTests : BaseSystemPermissionServiceTests, IAsyncDisposable
    {
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        private readonly TestEnvironment _environment = new TestEnvironment();
        private readonly PathService _paths = new PathService(Directory.CreateTempSubdirectory("sflw-permissions-").FullName);
        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();
        private RemoteDesktopSession? _session;
        private FakeAccessibility? _accessibility;

        public async ValueTask DisposeAsync()
        {
            _session?.Dispose();
            if (_accessibility != null)
                await _accessibility.DisposeAsync();

            _environment.Dispose();
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        // Browser tabs are on and desktop control is off, and KDE has no window control.
        protected override async Task<ISystemPermissionService> OpenAsync()
        {
            _accessibility = await FakeAccessibility.StartOnAsync(await TestBus.StartAsync(DBusAddress.Session));
            SystemPermissionService permissions = PermissionsOn("wayland", "KDE");
            permissions.RequestBrowserTabs();
            Settles(() => permissions.GetStatus().BrowserTabs!, PermissionStateEnum.GRANTED);

            return permissions;
        }


        // ================================================================
        // The rows
        // ================================================================

        [Fact]
        public void Where_StepinFlow_cannot_drive_the_desktop_each_row_says_why_and_nothing_is_asked()
        {
            using SystemPermissionService permissions = PermissionsOn("x11", "GNOME");

            permissions.StartAtLaunch();
            permissions.RequestDesktop().ShouldBeFalse();
            permissions.StopDesktop().ShouldBeFalse();
            permissions.RequestInput().ShouldBeFalse();
            permissions.StopInput().ShouldBeFalse();
            permissions.RequestWindow().ShouldBeFalse();
            permissions.StopWindow().ShouldBeFalse();
            permissions.RequestBrowserTabs().ShouldBeFalse();
            permissions.StopBrowserTabs().ShouldBeFalse();

            SystemPermissionStatusDto status = permissions.GetStatus();
            status.IsAsked.ShouldBeTrue();
            foreach (PermissionStatusDto? row in new[] { status.Desktop, status.Input, status.Window, status.BrowserTabs })
            {
                row.ShouldNotBeNull().State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
                row.Message.ShouldBe(DesktopEnvironment.UnsupportedReason());
            }

            _broadcast.Sent.ShouldBeEmpty();
        }

        // KDE's window manager takes a script from any program.
        [Theory]
        [InlineData("GNOME", true)]
        [InlineData("ubuntu:GNOME", true)]
        [InlineData("KDE", false)]
        public void Window_control_is_a_row_on_GNOME_alone(string desktop, bool isRow)
        {
            using SystemPermissionService permissions = PermissionsOn("wayland", desktop);

            (permissions.GetStatus().Window != null).ShouldBe(isRow);
            permissions.GetStatus().BrowserTabs.ShouldNotBeNull();
        }

        [Fact]
        public void On_KDE_a_request_for_window_control_does_nothing()
        {
            using SystemPermissionService permissions = PermissionsOn("wayland", "KDE");

            permissions.RequestWindow().ShouldBeFalse();
            permissions.StopWindow().ShouldBeFalse();
            _broadcast.Sent.ShouldBeEmpty();
        }

        [Fact]
        public void Before_launch_asks_desktop_control_is_off_without_a_word()
        {
            using SystemPermissionService permissions = PermissionsOn("wayland", "KDE");

            permissions.StopDesktop().ShouldBeFalse();

            permissions.GetStatus().Desktop.State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
            permissions.GetStatus().Desktop.Message.ShouldBeEmpty();
            _broadcast.Sent.ShouldBeEmpty();
        }


        // ================================================================
        // Launch
        // ================================================================

        [Fact]
        public async Task Launch_asks_the_person_and_turns_browser_tabs_on_and_the_card_hears_of_each()
        {
            TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            await using FakeAccessibility accessibility = await FakeAccessibility.StartOnAsync(bus);
            accessibility.IsOn = false;
            using FakeRemoteDesktop desktop = await FakeRemoteDesktop.StartAsync(bus.Address);
            desktop.Answer = 1;
            using SystemPermissionService permissions = PermissionsOn("wayland", "KDE");

            permissions.StartAtLaunch();

            await _broadcast.SentAsync(x => x is SystemPermissionStatusDto status && status.Desktop.State == PermissionStateEnum.WAITING);
            await _broadcast.SentAsync(x => x is SystemPermissionStatusDto status && status.Desktop.Message == "Access was refused in the desktop's dialog.");
            await _broadcast.SentAsync(x => x is SystemPermissionStatusDto status && status.BrowserTabs!.State == PermissionStateEnum.GRANTED);
            accessibility.IsOn.ShouldBeTrue();

            permissions.RequestDesktop().ShouldBeTrue();
            SpinWait.SpinUntil(() => desktop.Asked().Count(x => x == "Start") == 2, LONG_ENOUGH).ShouldBeTrue();
            _broadcast.Sent.ToList().ShouldAllBe(x => x.Type == BroadcastTypeEnum.SYSTEM_PERMISSION_CHANGED);
        }

        // GNOME has it from the sign-in before.
        [Fact]
        public async Task On_GNOME_launch_turns_window_control_on_where_its_extension_is_in_place()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeGnomeAccount account = new FakeGnomeAccount();
            new GnomeExtensionFiles(account.ExtensionsFolder).Install();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, account);
            using SystemPermissionService permissions = PermissionsOf(account);

            permissions.StartAtLaunch();

            await _broadcast.SentAsync(x => x is SystemPermissionStatusDto status && status.Window!.State == PermissionStateEnum.GRANTED);
            account.TurnedOn.ShouldBe([GnomeExtensionFiles.UUID]);
        }

        // What launch says is over by then: that it waits for desktop control, that there is none here, and
        // that browser tabs are on.
        [Fact]
        public async Task Once_StepinFlow_closes_the_card_hears_nothing_more()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartOnAsync(await TestBus.StartAsync(DBusAddress.Session));
            SystemPermissionService permissions = PermissionsOn("wayland", "KDE");
            permissions.StartAtLaunch();
            SpinWait.SpinUntil(() => _broadcast.Sent.Count == 3, LONG_ENOUGH).ShouldBeTrue();

            permissions.Dispose();
            accessibility.Turn(isOn: false);

            SpinWait.SpinUntil(() => _broadcast.Sent.Count > 3, TimeSpan.FromMilliseconds(300)).ShouldBeFalse();
        }


        // ================================================================
        // The buttons
        // ================================================================

        [Fact]
        public async Task Window_control_is_put_in_the_persons_account_and_taken_out_again()
        {
            await using TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            using FakeGnomeAccount account = new FakeGnomeAccount();
            using FakeGnomeShell shell = await FakeGnomeShell.StartAsync(bus.Address, account);
            using SystemPermissionService permissions = PermissionsOf(account);
            string extension = Path.Combine(account.ExtensionsFolder, GnomeExtensionFiles.UUID);

            permissions.RequestWindow().ShouldBeTrue();
            Settles(() => permissions.GetStatus().Window!, PermissionStateEnum.SIGN_OUT_NEEDED);
            Directory.Exists(extension).ShouldBeTrue();

            permissions.StopWindow().ShouldBeTrue();
            Settles(() => permissions.GetStatus().Window!, PermissionStateEnum.NOT_GRANTED);
            Directory.Exists(extension).ShouldBeFalse();
        }

        [Fact]
        public async Task Browser_tabs_are_turned_on_and_off()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartOnAsync(await TestBus.StartAsync(DBusAddress.Session));
            accessibility.IsOn = false;
            using SystemPermissionService permissions = PermissionsOn("wayland", "KDE");

            permissions.RequestBrowserTabs().ShouldBeTrue();
            Settles(() => permissions.GetStatus().BrowserTabs!, PermissionStateEnum.GRANTED);
            accessibility.IsOn.ShouldBeTrue();

            permissions.StopBrowserTabs().ShouldBeTrue();
            Settles(() => permissions.GetStatus().BrowserTabs!, PermissionStateEnum.NOT_GRANTED);
            accessibility.IsOn.ShouldBeFalse();
        }

        [Fact]
        public async Task Input_monitoring_asks_for_the_password()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Looks for pkexec, as on Linux.");
            Assert.SkipWhen(InputDevices.KeyboardOpens(), "Only where the keyboard does not open, as before StepinFlow's rule.");
            _environment.Set("PATH", "/nowhere");
            using SystemPermissionService permissions = PermissionsOn("wayland", "KDE");

            permissions.RequestInput().ShouldBeTrue();

            await _broadcast.SentAsync(x => x is SystemPermissionStatusDto status && status.Input.Message.Contains("pkexec", StringComparison.Ordinal));
            permissions.StopInput().ShouldBeFalse();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private SystemPermissionService PermissionsOn(string sessionType, string desktop)
        {
            _environment.SetDesktop(sessionType, desktop);

            DesktopPermissionToken token = new DesktopPermissionToken(_paths);
            _session = new RemoteDesktopSession(token, TimeProvider.System);
            return new SystemPermissionService(_session, token, _broadcast, new FakeInputListenerPlatform(), TimeProvider.System);
        }

        private SystemPermissionService PermissionsOf(FakeGnomeAccount account)
        {
            _environment.Set("XDG_DATA_HOME", account.DataFolder);
            return PermissionsOn("wayland", "GNOME");
        }

        private static void Settles(Func<PermissionStatusDto> row, PermissionStateEnum state)
        {
            SpinWait.SpinUntil(() => row().State == state, LONG_ENOUGH).ShouldBeTrue(row().State + " " + row().Message);
        }
    }
}
