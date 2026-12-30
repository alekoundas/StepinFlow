using System.Drawing;
using Core.Models.Business;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Screen;
using Platform.Linux.Tests.RemoteDesktop;
using Platform.Linux.Tests.Wayland;
using Tests.Shared;

namespace Platform.Linux.Tests.Screen
{
    /// <summary>The monitors that the person shared, as an area or a point names them.</summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class ScreenServiceTests : IDisposable
    {
        private readonly TestEnvironment _environment = new TestEnvironment();

        public ScreenServiceTests()
        {
            _environment.SetDesktop("wayland", "GNOME");
        }

        public void Dispose()
        {
            _environment.Dispose();
        }

        // The first one at 200%, so half as big in the desktop's own space.
        [Fact]
        public async Task Each_has_the_name_and_the_scale_the_desktop_gives_it()
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Outputs.Add(new FakeOutput { Name = "HDMI-A-1", Description = "LG Electronics 27GL850", Place = new Point(32, 0), Logical = new Rectangle(32, 0, 100, 60) });
            compositor.Outputs.Add(new FakeOutput { Name = "DP-1", Description = "Dell Inc. DELL U2720Q", Logical = new Rectangle(0, 0, 32, 24) });
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48), TestPicture.Colours(100, 60));
            desktop.Monitors[0].Size = new Size(32, 24);
            desktop.Monitors[1].Position = new Point(32, 0);
            using RemoteDesktopSession session = await desktop.OpenAsync();

            IReadOnlyList<MonitorInfo> monitors = new ScreenService(session).GetAllMonitors();

            monitors.Select(x => x.DeviceId).ShouldBe(["DP-1", "HDMI-A-1"]);
            monitors.Select(x => x.FriendlyName).ShouldBe(["Dell Inc. DELL U2720Q", "LG Electronics 27GL850"]);
            monitors.Select(x => x.IsPrimary).ShouldBe([true, false]);
            monitors.Select(x => x.Dpi).ShouldBe([192, 96]);
            monitors.Select(x => x.Bounds).ShouldBe([new Rectangle(0, 0, 64, 48), new Rectangle(64, 0, 100, 60)]);
        }

        [Fact]
        public async Task Where_the_desktop_does_not_name_them_they_are_numbered()
        {
            _environment.Set("WAYLAND_DISPLAY", "/nowhere");
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48), TestPicture.Colours(100, 60));
            using RemoteDesktopSession session = await desktop.OpenAsync();

            IReadOnlyList<MonitorInfo> monitors = new ScreenService(session).GetAllMonitors();

            monitors.Select(x => x.DeviceId).ShouldBe(["stream-0", "stream-1"]);
            monitors.Select(x => x.FriendlyName).ShouldBe(["stream-0", "stream-1"]);
            monitors.Select(x => x.Dpi).ShouldBe([96, 96]);
        }

        // No screenshot waits for the desktop's answer that way.
        [Fact]
        public async Task The_desktop_is_asked_about_them_again_only_once_one_changes_size()
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Outputs.Add(new FakeOutput { Name = "DP-1", Description = "Dell Inc. DELL U2720Q", Logical = new Rectangle(0, 0, 64, 48) });
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            ScreenService screen = new ScreenService(session);
            int visits = compositor.Visits;

            screen.GetAllMonitors();
            session.Streams().Capture(new Rectangle(0, 0, 64, 48));
            compositor.Visits.ShouldBe(visits);

            desktop.Monitors[0].Show(TestPicture.Colours(100, 60));
            SpinWait.SpinUntil(() => screen.GetAllMonitors()[0].Bounds.Size == new Size(100, 60), TimeSpan.FromSeconds(10)).ShouldBeTrue();
            compositor.Visits.ShouldBe(visits + 1);
        }

        // Neither its place nor its size, so its picture is all there is to go by.
        [Fact]
        public async Task One_the_desktop_says_nothing_of_is_as_its_picture()
        {
            _environment.Set("WAYLAND_DISPLAY", "/nowhere");
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            desktop.Monitors[0].Position = null;
            desktop.Monitors[0].Size = null;
            using RemoteDesktopSession session = await desktop.OpenAsync();

            MonitorInfo monitor = new ScreenService(session).GetAllMonitors().Single();

            monitor.Bounds.ShouldBe(new Rectangle(0, 0, 64, 48));
            monitor.IsPrimary.ShouldBeTrue();
            monitor.Dpi.ShouldBe(96);
        }
    }
}
