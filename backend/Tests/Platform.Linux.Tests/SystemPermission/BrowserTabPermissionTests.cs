using Core.Enums;
using Core.Models.Dtos;
using Platform.Linux.SystemPermission.BrowserTab;
using Platform.Linux.Tests.Accessibility;

namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>
    /// Browser tabs' row on Home's card, with <see cref="FakeAccessibility"/> for the desktop's
    /// accessibility. Nothing is asked for: the row follows the switch.
    /// </summary>
    public sealed class BrowserTabPermissionTests
    {
        [Fact]
        public async Task Off_at_launch_it_shows_off_and_turns_nothing_on()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            accessibility.IsOn = false;
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });

            permission.StartAtLaunch();

            (await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED)).Message.ShouldBeEmpty();
            accessibility.TimesTurnedOn.ShouldBe(0);
        }

        [Fact]
        public async Task On_at_launch_it_shows_on()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => { });

            permission.StartAtLaunch();

            (await SettledAsync(permission, PermissionStateEnum.GRANTED)).Message.ShouldBeEmpty();
        }

        // As the first tab read does, or the person.
        [Fact]
        public async Task Turned_on_while_StepinFlow_is_open_it_says_a_browser_from_before_needs_starting_again()
        {
            await using FakeAccessibility accessibility = await FakeAccessibility.StartAsync();
            accessibility.IsOn = false;
            int timesSaid = 0;
            using BrowserTabPermission permission = new BrowserTabPermission(accessibility.BusAddress, string.Empty, () => timesSaid++);
            permission.StartAtLaunch();
            await SettledAsync(permission, PermissionStateEnum.NOT_GRANTED);

            accessibility.Turn(true);

            (await SettledAsync(permission, PermissionStateEnum.GRANTED)).Message.ShouldContain("once it is started again");
            timesSaid.ShouldBe(1);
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

            (await SettledAsync(permission, PermissionStateEnum.UNSUPPORTED)).Message.ShouldContain("could not be asked");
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
            isSaid.ShouldBeFalse();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Its status once it is in this state. Off is where it begins too, so that one is waited for
        // until the look at launch is done.
        private static async Task<PermissionStatusDto> SettledAsync(BrowserTabPermission permission, PermissionStateEnum state)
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
