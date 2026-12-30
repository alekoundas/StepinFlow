using Core.Models.Business;
using Core.Paths;
using Platform.Linux.Windowing;
using System.Drawing;

namespace Platform.Linux.Tests.Windowing
{
    /// <summary>KDE's windows, with <see cref="FakeKWin"/> for KWin.</summary>
    public sealed class KWinWindowServiceTests : BaseLinuxWindowServiceTests
    {
        private readonly PathService _paths = new PathService(Directory.CreateTempSubdirectory("stepinflow-kwin-").FullName);

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        protected override async Task<IDisposable> StartWindowManagerAsync(string busAddress, FakeDesktop desktop)
        {
            return await FakeKWin.StartAsync(busAddress, desktop);
        }

        private protected override IWindowScript ScriptOn(string busAddress)
        {
            return new KWinScript(_paths, TimeProvider.System, busAddress, string.Empty);
        }

        // It has no title without the number, does not say which windows are maximised, and lets go of
        // a tiled one in another way.
        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public async Task On_Plasma_6_0_windows_are_found_and_resized_too(bool isMaximized, bool isTiled)
        {
            FakeDesktop plasma = new FakeDesktop { IsOldVersion = true, Windows = [new FakeWindow { IsMaximized = isMaximized, IsTiled = isTiled }] };
            await using StartedDesktop desktop = await StartAsync(plasma, MONITORS);

            WindowHandle window = desktop.FindWindow(FIRESTONE);
            desktop.Windows.ListWindows().ShouldHaveSingleItem().Title.ShouldBe("Firestone <2>");

            desktop.Windows.ResizeWindow(window, 1000, 600, ignoreWindowBorders: true).ShouldBeTrue();
            desktop.Windows.GetWindowBounds(window, ignoreWindowBorders: true).ShouldBe(new Rectangle(102, 110, 1000, 600));
        }
    }
}
