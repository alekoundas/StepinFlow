using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;
using Platform.Linux.DesktopAccess;
using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.Tests.DesktopAccess
{
    // None of these requests access: on a desktop that can grant it, its dialog would come up.
    public sealed class DesktopAccessServiceTests : IDisposable
    {
        private const string UNSUPPORTED_HERE = "Only where StepinFlow cannot drive the desktop, as on Windows and in CI.";
        private const string SUPPORTED_HERE = "Only on GNOME or KDE on Wayland.";

        private readonly RecordingBroadcastService _broadcast = new RecordingBroadcastService();
        private readonly RemoteDesktopSession _session = new RemoteDesktopSession(TimeProvider.System);
        private readonly DesktopAccessService _access;

        public DesktopAccessServiceTests()
        {
            _access = new DesktopAccessService(_session, _broadcast);
        }

        [Fact]
        public void Where_it_is_unsupported_the_card_says_why()
        {
            Assert.SkipUnless(_session.UnsupportedReason().Length > 0, UNSUPPORTED_HERE);

            DesktopAccessStatusDto status = _access.GetStatus();

            status.State.ShouldBe(DesktopAccessStateEnum.UNSUPPORTED);
            status.Message.ShouldBe(_session.UnsupportedReason());
        }

        [Fact]
        public void Where_it_is_unsupported_a_request_asks_nothing_and_the_card_is_told_nothing()
        {
            Assert.SkipUnless(_session.UnsupportedReason().Length > 0, UNSUPPORTED_HERE);

            _access.Request().ShouldBeFalse();

            _access.GetStatus().State.ShouldBe(DesktopAccessStateEnum.UNSUPPORTED);
            _broadcast.Sent.ShouldBeEmpty();
        }

        [Fact]
        public void Where_it_is_supported_access_is_not_granted_until_requested_and_nothing_is_said_yet()
        {
            Assert.SkipUnless(_session.UnsupportedReason().Length == 0, SUPPORTED_HERE);

            DesktopAccessStatusDto status = _access.GetStatus();

            status.State.ShouldBe(DesktopAccessStateEnum.NOT_GRANTED);
            status.Message.ShouldBeEmpty();
        }

        public void Dispose()
        {
            _session.Dispose();
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class RecordingBroadcastService : IIpcBroadcastService
        {
            public List<BroadcastTypeEnum> Sent { get; } = new List<BroadcastTypeEnum>();

            public ValueTask SendAsync<T>(BroadcastTypeEnum type, T payload)
            {
                Sent.Add(type);
                return ValueTask.CompletedTask;
            }
        }
    }
}
