using Core.Enums;
using Core.Models.Dtos;
using Platform.Linux.SystemPermission;
using Platform.Linux.Tests.Browser;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>
    /// Browser tabs' row on Home's card, with <see cref="FakeAccessibility"/> for the desktop's
    /// accessibility: turned on at launch where it is off, on by Request and off by Stop, and followed
    /// as anyone turns it.
    /// </summary>
    public sealed class BrowserTabPermissionTests
    {
        [Fact]
        public async Task Off_at_launch_it_is_turned_on_and_says_a_browser_from_before_needs_starting_again()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            accessibility.IsOn = false;
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });

            permission.StartAtLaunch();

            await SettledAsync(permission, PermissionStateEnum.GRANTED, "once it is started again");
            accessibility.IsOn.ShouldBeTrue();
            accessibility.TimesTurnedOn.ShouldBe(1);
        }

        [Fact]
        public async Task On_at_launch_it_shows_on_and_is_left_alone()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });

            permission.StartAtLaunch();

            (await SettledAsync(permission, PermissionStateEnum.GRANTED)).Message.ShouldBeEmpty();
            accessibility.TimesTurnedOn.ShouldBe(0);
        }

        [Fact]
        public async Task Stop_turns_it_off_for_the_desktop_and_Request_turns_it_on_again()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });
            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.GRANTED);

            permission.Stop().ShouldBeTrue();

            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldBeEmpty();
            accessibility.IsOn.ShouldBeFalse();

            permission.Request().ShouldBeTrue();

            await SettledAsync(permission, PermissionStateEnum.GRANTED, "once it is started again");
            accessibility.IsOn.ShouldBeTrue();
            accessibility.TimesTurnedOn.ShouldBe(1);
        }

        [Fact]
        public async Task Request_and_Stop_refuse_where_they_would_change_nothing()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });
            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.GRANTED);

            permission.Request().ShouldBeFalse();
            accessibility.Turn(false);
            await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED);
            permission.Stop().ShouldBeFalse();

            accessibility.TimesTurnedOn.ShouldBe(0);
        }

        // As a desktop that keeps the switch from programs.
        [Fact]
        public async Task A_switch_the_desktop_will_not_turn_stays_off_and_says_why()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            accessibility.IsOn = false;
            accessibility.RefusesTurns = true;
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });

            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED, "could not be turned on");

            permission.Request().ShouldBeTrue();

            await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED, "could not be turned on");
            accessibility.TimesTurnedOn.ShouldBe(2);
            accessibility.IsOn.ShouldBeFalse();
        }

        // As the person does with busctl, or a screen reader as it starts.
        [Fact]
        public async Task Turned_on_while_StepinFlow_is_open_it_says_a_browser_from_before_needs_starting_again()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            int timesSaid = 0;
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => timesSaid++);
            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.GRANTED);
            accessibility.Turn(false);
            await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED);

            accessibility.Turn(true);

            await SettledAsync(permission, PermissionStateEnum.GRANTED, "once it is started again");
            timesSaid.ShouldBe(3);
        }

        [Fact]
        public async Task Turned_off_while_StepinFlow_is_open_it_shows_off()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });
            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.GRANTED);

            accessibility.Turn(false);

            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_desktop_without_accessibility_has_it_unavailable_and_says_why()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            accessibility.IsInstalled = false;
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });

            permission.StartAtLaunch();

            await SettledAsync(permission, PermissionStateEnum.UNSUPPORTED, "could not be asked");
            permission.Request().ShouldBeFalse();
        }

        // As when it is taken off the system while StepinFlow is open.
        [Fact]
        public async Task Accessibility_that_has_gone_since_leaves_it_off_and_says_why()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });
            accessibility.IsInstalled = false;

            permission.Request().ShouldBeTrue();

            await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED, "The name org.a11y.Bus was not provided");
        }

        // The switch for screen readers is beside it.
        [Fact]
        public async Task Another_switch_of_the_desktops_accessibility_changes_nothing()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            int timesSaid = 0;
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => timesSaid++);
            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.GRANTED);

            accessibility.TurnScreenReader(isOn: true);
            accessibility.Turn(isOn: false);

            await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED);
            timesSaid.ShouldBe(2);
        }

        [Fact]
        public async Task Once_StepinFlow_closes_it_follows_the_switch_no_more()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });
            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.GRANTED);

            permission.Dispose();
            accessibility.Turn(isOn: false);

            SpinWait.SpinUntil(() => permission.GetStatus().State != PermissionStateEnum.GRANTED, TimeSpan.FromMilliseconds(300)).ShouldBeFalse();
        }

        // As on Windows, and in a session with no bus.
        [Fact]
        public void Where_it_cannot_be_asked_it_is_unavailable_from_the_start_and_says_why()
        {
            bool isSaid = false;
            using BrowserTabPermission unsupported = new BrowserTabPermission("unix:path=/nowhere", "This session is not on Wayland.", () => isSaid = true);
            using BrowserTabPermission noBus = new BrowserTabPermission(null, string.Empty, () => isSaid = true);

            unsupported.StartAtLaunch();
            noBus.StartAtLaunch();

            (unsupported.GetStatus().State, unsupported.GetStatus().Message).ShouldBe((PermissionStateEnum.UNSUPPORTED, "This session is not on Wayland."));
            noBus.GetStatus().State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            noBus.GetStatus().Message.ShouldContain("no D-Bus session bus");
            unsupported.Request().ShouldBeFalse();
            unsupported.Stop().ShouldBeFalse();
            noBus.Request().ShouldBeFalse();
            noBus.Stop().ShouldBeFalse();
            isSaid.ShouldBeFalse();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Its status once it is in this state and says this. Off with nothing to say is where it
        // begins too, so that one is waited for until the look at launch is done.
        private static async Task<PermissionStatusDto> SettledAsync(BrowserTabPermission permission, PermissionStateEnum state, string saying = "")
        {
            if (state == PermissionStateEnum.NOT_GRANTED && saying.Length == 0)
                await Task.Delay(400, Ct);

            for (int i = 0; i < 100 && !IsSaying(permission.GetStatus(), state, saying); i++)
                await Task.Delay(50, Ct);

            PermissionStatusDto status = permission.GetStatus();
            status.State.ShouldBe(state, status.Message);
            status.Message.ShouldContain(saying);
            return status;
        }

        private static bool IsSaying(PermissionStatusDto status, PermissionStateEnum state, string saying)
        {
            return status.State == state && status.Message.Contains(saying, StringComparison.Ordinal);
        }
    }
}
