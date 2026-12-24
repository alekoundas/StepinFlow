using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.Tests.RemoteDesktop
{
    public sealed class DesktopEnvironmentTests
    {
        [Theory]
        [InlineData("wayland", "GNOME")]
        [InlineData("wayland", "ubuntu:GNOME")]
        [InlineData("wayland", "KDE")]
        [InlineData("Wayland", "kde")]
        public void GNOME_and_KDE_on_Wayland_are_driven(string sessionType, string currentDesktop)
        {
            DesktopEnvironment.UnsupportedReason(sessionType, currentDesktop).ShouldBeEmpty();
        }

        [Fact]
        public void An_X11_session_is_named_and_the_way_out_given()
        {
            string why = DesktopEnvironment.UnsupportedReason("x11", "X-Cinnamon");

            why.ShouldContain("this session is x11");
            why.ShouldContain("Choose a Wayland session");
        }

        [Fact]
        public void A_session_that_says_nothing_is_not_taken_for_Wayland()
        {
            DesktopEnvironment.UnsupportedReason(null, null).ShouldContain("not a Wayland one");
        }

        [Theory]
        [InlineData("sway", "this desktop is sway")]
        [InlineData("Hyprland", "this desktop is Hyprland")]
        [InlineData("", "this desktop is not named")]
        public void Another_Wayland_desktop_is_named(string currentDesktop, string expected)
        {
            DesktopEnvironment.UnsupportedReason("wayland", currentDesktop).ShouldContain(expected);
        }

        [Theory]
        [InlineData("GNOME", true)]
        [InlineData("ubuntu:GNOME", true)]
        [InlineData("KDE", false)]
        [InlineData(null, false)]
        public void Ubuntu_names_its_GNOME_with_a_prefix(string? currentDesktop, bool isGnome)
        {
            DesktopEnvironment.IsGnome(currentDesktop).ShouldBe(isGnome);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void An_answer_with_the_keyboard_and_the_mouse_is_enough(bool isGnome)
        {
            DesktopEnvironment.MissingInputReason(true, true, isGnome).ShouldBeEmpty();
        }

        [Fact]
        public void On_GNOME_an_answer_without_them_names_its_switch()
        {
            string why = DesktopEnvironment.MissingInputReason(false, false, true);

            why.ShouldContain("not use the keyboard and mouse");
            why.ShouldContain("turn on Allow Remote Interaction");
        }

        [Theory]
        [InlineData(true, false, "allow the mouse in the dialog")]
        [InlineData(false, true, "allow the keyboard in the dialog")]
        [InlineData(false, false, "allow the keyboard and mouse in the dialog")]
        public void Elsewhere_it_names_what_was_left_out(bool hasKeyboard, bool hasMouse, string expected)
        {
            string why = DesktopEnvironment.MissingInputReason(hasKeyboard, hasMouse, false);

            why.ShouldContain(expected);
            why.ShouldNotContain("Allow Remote Interaction");
        }
    }
}
