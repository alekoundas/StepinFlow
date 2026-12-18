using Core.Models.Business;
using Platform.Linux.Enums;
using Platform.Linux.SystemPermission.Window;
using Platform.Linux.Windowing;
using System.Drawing;

namespace Platform.Linux.Tests.Windowing
{
    /// <summary>GNOME's windows, with <see cref="FakeGnomeShell"/> for GNOME Shell and the extension turned on.</summary>
    public sealed class GnomeWindowServiceTests : BaseLinuxWindowServiceTests
    {
        private readonly FakeGnomeAccount _account = new FakeGnomeAccount();

        protected override async Task<IDisposable> StartWindowManagerAsync(string busAddress, FakeDesktop desktop)
        {
            if (desktop.IsOldVersion)
                _account.GnomeVersion = "46.0";

            new GnomeExtensionFiles(_account.ExtensionsFolder).Install();
            _account.TurnedOn.Add(GnomeExtensionFiles.UUID);

            return await FakeGnomeShell.StartAsync(busAddress, _account, desktop);
        }

        protected override IWindowScript ScriptOn(string busAddress)
        {
            return new GnomeExtension(busAddress, string.Empty);
        }

        public override void Dispose()
        {
            _account.Dispose();
            base.Dispose();
        }

        [Theory]
        [InlineData("NORMAL", true)]
        [InlineData("DIALOG", true)]
        [InlineData("MODAL_DIALOG", true)]
        [InlineData("UTILITY", true)]
        [InlineData("DESKTOP", false)]
        [InlineData("SPLASHSCREEN", false)]
        [InlineData("TOOLTIP", false)]
        [InlineData("NOTIFICATION", false)]
        public async Task A_window_is_listed_by_its_type(string type, bool isListed)
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { Kind = type });

            desktop.Windows.FindWindow(FIRESTONE).IsValid.ShouldBe(isListed);
        }

        // GNOME gives nothing at all in place of either.
        [Fact]
        public async Task A_window_without_a_title_or_a_class_has_empty_ones()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { ProcessId = 0, WindowClass = string.Empty }, new FakeWindow { Title = string.Empty, IsInFront = true });

            desktop.Windows.GetApplicationWindows().ShouldHaveSingleItem().ProcessName.ShouldBe(string.Empty);
            desktop.Windows.FindWindow(FIRESTONE).IsValid.ShouldBeFalse();
            desktop.Windows.GetWindowInFront().Title.ShouldBe(string.Empty);
        }

        [Fact]
        public async Task A_window_on_another_workspace_is_found_and_is_not_at_a_point()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { Title = "Here" }, new FakeWindow { Title = "Elsewhere", IsOnAnotherWorkspace = true });

            desktop.WindowTitled("Elsewhere").IsValid.ShouldBeTrue();
            desktop.Windows.GetWindowAt(new Point(200, 200)).Title.ShouldBe("Here");
        }

        // Mutter counts the shadow of such a window to its inside.
        [Fact]
        public async Task A_window_that_draws_its_own_title_bar_is_the_same_inside_and_out()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { TitleBar = 0, Border = 0, Shadow = 23, DrawsAfterMs = 80 });

            WindowHandle window = desktop.Windows.FindWindow(FIRESTONE);
            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: true).ShouldBe(new Rectangle(100, 80, 1280, 750));
            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(new Rectangle(100, 80, 1280, 750));

            desktop.Windows.ResizeWindow(window, 1000, 600, ignoreWindowBorders: true).ShouldBeTrue();
            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(new Rectangle(100, 80, 1000, 600));
        }

        [Theory]
        [InlineData(150, true)]
        [InlineData(5_000, false)]
        public async Task A_program_that_takes_the_keys_itself_is_given_a_moment(int takesKeysAfterMs, bool isInFront)
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { TakesKeysAfterMs = takesKeysAfterMs });

            desktop.Windows.FocusWindow(desktop.Windows.FindWindow(FIRESTONE)).ShouldBe(isInFront);
        }

        // Mutter has whole pixels of its own, two of the monitor's each at 200%. Asking again would change
        // nothing, and would take a second.
        [Fact]
        public async Task A_size_between_two_of_its_pixels_is_as_near_as_it_gets()
        {
            await using StartedDesktop desktop = await StartAsync(new FakeWindow { X = 2000, Y = 50, Width = 800, Height = 500 });

            WindowHandle window = desktop.Windows.FindWindow(FIRESTONE);
            desktop.Windows.ResizeWindow(window, 1601, 901, ignoreWindowBorders: false).ShouldBeTrue();

            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: false).ShouldBe(new Rectangle(2080, 100, 1602, 902));
            desktop.Script.TimesAsked(WindowRequestTypeEnum.PLACE).ShouldBe(1);
        }

        // It takes the directions in the call itself.
        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public async Task On_GNOME_46_a_window_comes_out_of_full_size_too(bool isMaximized, bool isTiled)
        {
            FakeDesktop gnome = new FakeDesktop { IsOldVersion = true, Windows = [new FakeWindow { IsMaximized = isMaximized, IsTiled = isTiled }] };
            await using StartedDesktop desktop = await StartAsync(gnome, MONITORS);

            WindowHandle window = desktop.Windows.FindWindow(FIRESTONE);
            desktop.Windows.ResizeWindow(window, 1000, 600, ignoreWindowBorders: true).ShouldBeTrue();

            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: true).ShouldBe(new Rectangle(102, 110, 1000, 600));
        }
    }
}
