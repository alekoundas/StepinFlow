using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using Core.Ports;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.SystemPermission;

namespace Platform.Linux.Tests.SystemPermission
{
    // None of these request anything: on a desktop that can grant them, its dialogs would come up.
    public sealed class SystemPermissionServiceTests : IDisposable
    {
        private const string UNSUPPORTED_HERE = "Only where StepinFlow cannot drive the desktop, as on Windows and in CI.";
        private const string SUPPORTED_HERE = "Only on GNOME or KDE on Wayland.";

        private readonly RecordingBroadcastService _broadcast = new RecordingBroadcastService();
        private readonly RemoteDesktopSession _session = new RemoteDesktopSession(TimeProvider.System);
        private readonly SystemPermissionService _permissions;

        public SystemPermissionServiceTests()
        {
            _permissions = new SystemPermissionService(_session, _broadcast, new SilentInputRecordService(), TimeProvider.System);
        }

        [Fact]
        public void Where_they_are_unsupported_the_card_says_why()
        {
            Assert.SkipUnless(LinuxDesktop.UnsupportedReason().Length > 0, UNSUPPORTED_HERE);

            SystemPermissionStatusDto status = _permissions.GetStatus();

            status.IsAsked.ShouldBeTrue();
            status.Desktop.State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            status.Desktop.Message.ShouldBe(LinuxDesktop.UnsupportedReason());
            status.Input.State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            status.Input.Message.ShouldBe(LinuxDesktop.UnsupportedReason());
            status.BrowserTabs.ShouldNotBeNull().State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            status.BrowserTabs.Message.ShouldBe(LinuxDesktop.UnsupportedReason());
        }

        // KDE's window manager takes a script from any program.
        [Fact]
        public void Window_control_is_a_permission_on_GNOME_alone()
        {
            (_permissions.GetStatus().Window != null).ShouldBe(LinuxDesktop.IsGnome());
        }

        // The desktop's accessibility, which GNOME and KDE both have.
        [Fact]
        public void Browser_tabs_are_a_row_on_every_desktop()
        {
            _permissions.GetStatus().BrowserTabs.ShouldNotBeNull();
        }

        [Fact]
        public void Where_they_are_unsupported_nothing_is_asked_and_the_card_is_told_nothing()
        {
            Assert.SkipUnless(LinuxDesktop.UnsupportedReason().Length > 0, UNSUPPORTED_HERE);

            _permissions.RequestDesktop().ShouldBeFalse();
            _permissions.StopDesktop().ShouldBeFalse();
            _permissions.RequestInput().ShouldBeFalse();
            _permissions.StopInput().ShouldBeFalse();
            _permissions.RequestWindow().ShouldBeFalse();
            _permissions.StopWindow().ShouldBeFalse();
            _permissions.RequestBrowserTabs().ShouldBeFalse();
            _permissions.StopBrowserTabs().ShouldBeFalse();

            _permissions.GetStatus().Desktop.State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            _permissions.GetStatus().Input.State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            _permissions.GetStatus().BrowserTabs.ShouldNotBeNull().State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            _broadcast.Sent.ShouldBeEmpty();
        }

        [Fact]
        public void Where_it_is_supported_desktop_control_is_off_until_requested_and_nothing_is_said_yet()
        {
            Assert.SkipUnless(LinuxDesktop.UnsupportedReason().Length == 0, SUPPORTED_HERE);

            PermissionStatusDto desktop = _permissions.GetStatus().Desktop;

            desktop.State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
            desktop.Message.ShouldBeEmpty();
        }

        [Fact]
        public void Where_it_is_supported_a_stop_before_desktop_control_is_on_does_nothing()
        {
            Assert.SkipUnless(LinuxDesktop.UnsupportedReason().Length == 0, SUPPORTED_HERE);

            _permissions.StopDesktop().ShouldBeFalse();

            _permissions.GetStatus().Desktop.State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
            _broadcast.Sent.ShouldBeEmpty();
        }

        public void Dispose()
        {
            _permissions.Dispose();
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

        // A hook that hears nothing: these tests never start it.
        private sealed class SilentInputRecordService : IInputRecordService
        {
            public event Action<RecordedInput>? ActionRecorded { add { } remove { } }
            public event Action<RecordedInput>? PersonKeyChanged { add { } remove { } }

            public void StartListeningForKeys()
            {
            }

            public void StopListeningForKeys()
            {
            }

            public Task StartGlobalHookAsync(CancellationToken ct)
            {
                return Task.CompletedTask;
            }

            public Task<string?> StartRecordingAllAsync()
            {
                return Task.FromResult<string?>(null);
            }

            public Task<bool> StopRecordingAllAsync()
            {
                return Task.FromResult(false);
            }

            public void HoldBackPresses(IReadOnlyList<PressGesture> gestures)
            {
            }

            public Task<bool> StartRecordingOverlayAsync()
            {
                return Task.FromResult(false);
            }

            public Task<bool> StopRecordingOverlayAsync()
            {
                return Task.FromResult(false);
            }

            public Task<bool> StartRecordingPointCaptureAsync()
            {
                return Task.FromResult(false);
            }

            public Task<bool> StopRecordingPointCaptureAsync()
            {
                return Task.FromResult(false);
            }

            public Task<bool> StartRecordingHotkeyAsync()
            {
                return Task.FromResult(false);
            }

            public Task<bool> StopRecordingHotkeyAsync()
            {
                return Task.FromResult(false);
            }
        }
    }
}
