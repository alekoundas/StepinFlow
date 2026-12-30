using Platform.Linux.Processes;

namespace Platform.Linux.Tests.Processes
{
    /// <summary>
    /// The packaged app a process's systemd scope names, as Snap and Flatpak name them.
    /// </summary>
    public sealed class AppScopeTests
    {
        [Fact]
        public void The_unit_is_the_last_part_of_the_unified_cgroup()
        {
            string cgroup = "1:name=systemd:/old\n0::/user.slice/user-1000.slice/user@1000.service/app.slice/snap.firefox.firefox-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope\n";

            AppScope.UnitOf(cgroup).ShouldBe("snap.firefox.firefox-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope");
        }

        // As on a systemd from before it, or of a process that has exited.
        [Theory]
        [InlineData("1:name=systemd:/user.slice/app-gnome-firefox-4821.scope\n")]
        [InlineData("")]
        public void Without_the_unified_cgroup_there_is_no_unit(string cgroup)
        {
            AppScope.UnitOf(cgroup).ShouldBeNull();
        }

        [Theory]
        [InlineData("snap.firefox.firefox-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope", "firefox")]
        [InlineData("snap.code.code.0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope", "code")]
        [InlineData("snap.libreoffice.writer-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope", "libreoffice.writer")]
        [InlineData("snap.firefox_beta.firefox-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope", "firefox_beta")]
        public void A_snap_apps_unit_names_its_command(string unit, string command)
        {
            AppScope.SnapCommandOf(unit).ShouldBe(command);
        }

        [Theory]
        [InlineData("app-flatpak-org.mozilla.firefox-4821.scope", "org.mozilla.firefox")]
        [InlineData("app-flatpak-org.example.My\\x2dApp-4821.scope", "org.example.My-App")]
        [InlineData("app-flatpak-org.example.Box20-4821.scope", "org.example.Box20")]
        public void A_flatpak_apps_unit_names_its_id(string unit, string id)
        {
            AppScope.FlatpakIdOf(unit).ShouldBe(id);
        }

        // The menu's, a terminal's and the session's, and a snap's hook and service.
        [Theory]
        [InlineData("app-gnome-firefox-4821.scope")]
        [InlineData("app-org.kde.dolphin@1b2c3d4e5f.service")]
        [InlineData("vte-spawn-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope")]
        [InlineData("session-3.scope")]
        [InlineData("snap.firefox.hook.configure-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope")]
        [InlineData("snap.cups.cupsd.service")]
        public void Any_other_unit_names_no_package(string unit)
        {
            AppScope.SnapCommandOf(unit).ShouldBeNull();
            AppScope.FlatpakIdOf(unit).ShouldBeNull();
        }

        // Named after neither, by a person or by a newer version of theirs.
        [Theory]
        [InlineData("snap.code.code.scope")]
        [InlineData("snap.firefox.firefox-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5exy.scope")]
        [InlineData("snap.firefox.firefox_0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope")]
        [InlineData("snap..firefox-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope")]
        [InlineData("snap.0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope")]
        [InlineData("app-flatpak-org.example.App.scope")]
        [InlineData("app-flatpak-org.example.App-.scope")]
        [InlineData("app-flatpak-org.example.App-48x1.scope")]
        public void Nor_does_one_that_only_starts_as_theirs_do(string unit)
        {
            AppScope.SnapCommandOf(unit).ShouldBeNull();
            AppScope.FlatpakIdOf(unit).ShouldBeNull();
        }
    }
}
