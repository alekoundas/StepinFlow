using Platform.Linux.Input;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Screen;
using System.Drawing;

namespace Platform.Linux.Tests.RemoteDesktop
{
    // None of these opens a session: on a desktop that can have one, it stays closed until OpenAsync.
    public sealed class RemoteDesktopSessionTests : IDisposable
    {
        private const string UNSUPPORTED_HERE = "Only where StepinFlow cannot drive the desktop, as on Windows and in CI.";
        private const string SUPPORTED_HERE = "Only on GNOME or KDE on Wayland.";

        private readonly RemoteDesktopSession _session = new RemoteDesktopSession(TimeProvider.System);

        [Fact]
        public void Where_it_is_unsupported_every_screenshot_and_press_says_why()
        {
            Assert.SkipUnless(_session.UnsupportedReason().Length > 0, UNSUPPORTED_HERE);

            foreach (Action use in Uses())
                Should.Throw<InvalidOperationException>(use).Message.ShouldBe(_session.UnsupportedReason());
        }

        // Before it reads the keyboard layouts, which on such a desktop may not be there.
        [Fact]
        public void Where_it_is_unsupported_typing_says_why()
        {
            Assert.SkipUnless(_session.UnsupportedReason().Length > 0, UNSUPPORTED_HERE);
            using KdeActiveLayout activeLayout = new KdeActiveLayout(null);
            InputSimulatorService input = new InputSimulatorService(new MouseService(_session, TimeProvider.System), _session, activeLayout);

            Should.Throw<InvalidOperationException>(() => input.SimulateKeyboard("ψ", TestContext.Current.CancellationToken)).Message.ShouldBe(_session.UnsupportedReason());
        }

        [Fact]
        public async Task Where_it_is_unsupported_opening_says_why_and_leaves_none_open()
        {
            Assert.SkipUnless(_session.UnsupportedReason().Length > 0, UNSUPPORTED_HERE);

            InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(() => _session.OpenAsync((string reason) => { }, CancellationToken.None));

            refused.Message.ShouldBe(_session.UnsupportedReason());
            _session.IsOpen().ShouldBeFalse();
        }

        [Fact]
        public void Before_it_opens_every_screenshot_and_press_points_to_Home()
        {
            Assert.SkipUnless(_session.UnsupportedReason().Length == 0, SUPPORTED_HERE);

            foreach (Action use in Uses())
                Should.Throw<InvalidOperationException>(use).Message.ShouldBe("Desktop control is off. StepinFlow cannot see the screen or press keys until it is allowed on Home.");
        }

        [Fact]
        public async Task Once_disposed_it_neither_opens_nor_hands_out_streams()
        {
            _session.Dispose();

            await Should.ThrowAsync<ObjectDisposedException>(() => _session.OpenAsync((string reason) => { }, CancellationToken.None));
            Should.Throw<ObjectDisposedException>(() => _session.Streams());
        }

        public void Dispose()
        {
            _session.Dispose();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The session's own calls, and the adapters' that go through it.
        private List<Action> Uses()
        {
            SharedMonitor monitor = new SharedMonitor { DeviceId = "DP-1", NodeId = 41, Bounds = new Rectangle(0, 0, 1920, 1080) };
            MouseService mouse = new MouseService(_session, TimeProvider.System);
            ScreenService screen = new ScreenService(_session);

            return
            [
                () => _session.Streams(),
                () => _session.MovePointer(monitor, new PointF(10, 10)),
                () => _session.PressButton(0x110, true),
                () => _session.Scroll(false, 1),
                () => _session.PressKey(30, true),
                () => _session.PressKeysym(0x61, true),
                () => _session.WaitForPresses(),
                () => mouse.CursorPosition(),
                () => mouse.MoveCursor(10, 10),
                () => screen.GetAllMonitors(),
            ];
        }
    }
}
