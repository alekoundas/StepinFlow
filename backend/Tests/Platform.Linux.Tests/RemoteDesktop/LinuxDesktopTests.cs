using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.Tests.RemoteDesktop
{
    public sealed class LinuxDesktopTests
    {
        [Theory]
        [InlineData("wayland", "GNOME")]
        [InlineData("wayland", "ubuntu:GNOME")]
        [InlineData("wayland", "KDE")]
        [InlineData("Wayland", "kde")]
        public void GNOME_and_KDE_on_Wayland_are_driven(string sessionType, string currentDesktop)
        {
            LinuxDesktop.UnsupportedReason(sessionType, currentDesktop).ShouldBeEmpty();
        }

        [Fact]
        public void An_X11_session_is_named_and_the_way_out_given()
        {
            string why = LinuxDesktop.UnsupportedReason("x11", "X-Cinnamon");

            why.ShouldContain("this session is x11");
            why.ShouldContain("Choose a Wayland session");
        }

        [Fact]
        public void A_session_that_says_nothing_is_not_taken_for_Wayland()
        {
            LinuxDesktop.UnsupportedReason(null, null).ShouldContain("not a Wayland one");
        }

        [Theory]
        [InlineData("sway", "this desktop is sway")]
        [InlineData("Hyprland", "this desktop is Hyprland")]
        [InlineData("", "this desktop is not named")]
        public void Another_Wayland_desktop_is_named(string currentDesktop, string expected)
        {
            LinuxDesktop.UnsupportedReason("wayland", currentDesktop).ShouldContain(expected);
        }

        [Theory]
        [InlineData("GNOME", true)]
        [InlineData("ubuntu:GNOME", true)]
        [InlineData("KDE", false)]
        [InlineData(null, false)]
        public void Ubuntu_names_its_GNOME_with_a_prefix(string? currentDesktop, bool isGnome)
        {
            LinuxDesktop.IsGnome(currentDesktop).ShouldBe(isGnome);
        }
    }
}
